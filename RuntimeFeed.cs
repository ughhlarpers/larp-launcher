using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal enum RuntimeFeedState { Current, NewVersion, Replaced, Unavailable, Error }

// Discovery results are intentionally separate from the Release objects accepted by the installer.
internal sealed class RuntimeFeedResult {
    internal RuntimeSource Source;
    internal string Gpu, VersionLabel, PageUrl, Detail;
    internal RuntimeFeedState State;
    internal bool ReviewedAssetChanged;
    internal Release PublisherRelease;
    internal Asset PublisherAsset;
}

internal static class RuntimeFeed {
    const string Numeric = @"[0-9]{1,8}(?:\.[0-9]{1,8}){1,3}";
    const int PageSize = 50, MaxPages = 2, TimeoutMs = 12000, MaxPageBytes = 8 * 1024 * 1024;

    internal static RuntimeFeedResult[] Check(RuntimeSource source, IEnumerable<CuratedBuild> reviewed) {
        return Classify(source, reviewed, ReadPages(source));
    }

    static IEnumerable<Release> ReadPages(RuntimeSource source) {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var timer = Stopwatch.StartNew();
        var json = new JavaScriptSerializer { MaxJsonLength = MaxPageBytes };
        for (int page = 1; page <= MaxPages; page++) {
            string url = source.Api + "/releases?" + (source.IsGitHub ? "per_page=" : "limit=") + PageSize + "&page=" + page;
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "Larp-Windows-Launcher/1";
            request.Accept = "application/json";
            request.AllowAutoRedirect = false;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            request.Timeout = request.ReadWriteTimeout = RemainingTime(timer);
            Release[] rows;
            using (var response = (HttpWebResponse)request.GetResponse()) {
                if (response.StatusCode != HttpStatusCode.OK) throw new InvalidDataException("Unexpected release feed response.");
                using (var input = response.GetResponseStream())
                using (var pageBytes = new MemoryStream()) {
                    byte[] buffer = new byte[16384];
                    int count;
                    while ((count = input.Read(buffer, 0, buffer.Length)) > 0) {
                        RemainingTime(timer);
                        if (count > MaxPageBytes - pageBytes.Length) throw new InvalidDataException("Oversized release feed.");
                        pageBytes.Write(buffer, 0, count);
                    }
                    rows = json.Deserialize<Release[]>(Encoding.UTF8.GetString(pageBytes.GetBuffer(), 0, (int)pageBytes.Length));
                }
            }
            if (rows == null) throw new InvalidDataException("Missing release feed.");
            foreach (var row in rows) yield return row;
            if (rows.Length < PageSize) yield break;
        }
    }

    static int RemainingTime(Stopwatch timer) {
        int remaining = TimeoutMs - (int)timer.ElapsedMilliseconds;
        if (remaining <= 0) throw new TimeoutException();
        return remaining;
    }

    internal static RuntimeFeedResult[] Classify(RuntimeSource source, IEnumerable<CuratedBuild> reviewed, IEnumerable<Release> releases) {
        var channels = reviewed.Where(b => b.Source == source).GroupBy(b => b.Gpu)
            .Select(g => g.OrderByDescending(b => b.ReleaseVersion).First()).ToArray();
        try {
            var published = releases.Where(r => r != null && !r.draft && !r.prerelease && r.assets != null &&
                !String.IsNullOrEmpty(r.tag_name)).ToArray();
            return channels.Select(b => {
                var result = Compare(b, published);
                result.ReviewedAssetChanged = ChangedAtReviewedTag(b, published);
                return result;
            }).ToArray();
        } catch (Exception ex) {
            var httpError = ex as WebException;
            var response = httpError == null ? null : httpError.Response as HttpWebResponse;
            bool limited = response != null && ((int)response.StatusCode == 429 ||
                (response.StatusCode == HttpStatusCode.Forbidden && response.Headers["X-RateLimit-Remaining"] == "0"));
            if (response != null) response.Dispose();
            string detail = limited ? "The publisher's request limit was reached. Try again later." : "Couldn't read this publisher's release feed. Try again later.";
            return channels.Select(b => Result(b, RuntimeFeedState.Error, b.DisplayTag, null, detail)).ToArray();
        }
    }

    static bool ChangedAtReviewedTag(CuratedBuild build, Release[] releases) {
        var tags = releases.Where(r => r.tag_name == build.Tag).ToArray();
        if (tags.Length != 1 || tags[0].assets.Any(a => a == null || String.IsNullOrEmpty(a.name))) return false;
        var release = tags[0];
        var names = release.assets.Where(a => a.name == build.Name).ToArray();
        if (names.Length == 0) return true;
        if (names.Length != 1 || !build.Source.OwnsAsset(release, names[0])) return false;
        string sha = Packages.Digest(release, names[0]);
        return names[0].size != build.Bytes || (sha != null &&
            !String.Equals(sha, "sha256:" + build.Sha, StringComparison.OrdinalIgnoreCase));
    }

    sealed class Candidate {
        internal Release Release;
        internal Asset Asset;
        internal Version Version;
        internal bool Known;
    }

    static RuntimeFeedResult Compare(CuratedBuild build, Release[] releases) {
        var reviewedVersion = build.ReleaseVersion;
        var matches = new List<Candidate>();
        foreach (var release in releases) {
            string v = TagVersion(build, release.tag_name);
            if (v == null) continue;
            foreach (var asset in release.assets) {
                if (!build.Source.OwnsAsset(release, asset)) continue;
                Version version = AssetVersion(build, v, asset.name);
                bool known = version != null;
                if (!known && (!IsPossibleWindowsPackage(build, asset.name) ||
                    !Version.TryParse(v, out version) || version <= reviewedVersion)) continue;
                if (version != null && version >= reviewedVersion)
                    matches.Add(new Candidate { Version = version, Release = release, Asset = asset, Known = known });
            }
        }
        if (matches.Count == 0) return Result(build, RuntimeFeedState.Unavailable, build.DisplayTag, null,
            "The reviewed package wasn't found in the recent stable releases for this channel.");

        var latest = matches.OrderByDescending(m => m.Version).First().Version;
        var newest = matches.Where(m => m.Version == latest).ToArray();
        var candidateTags = newest.Select(m => m.Release.tag_name).Distinct().ToArray();
        string pageTag = candidateTags.Length == 1 ? candidateTags[0] : null;
        var candidates = newest.Where(m => m.Known).ToArray();
        string label = "v" + latest.ToString();
        if (candidates.Length == 0) return Result(build, RuntimeFeedState.NewVersion, label, pageTag,
            "The publisher has a newer release with an unfamiliar Windows package. Its layout needs review.");
        var pinned = candidates.Where(m => m.Release.tag_name == build.Tag && m.Asset.name == build.Name).ToArray();
        var choice = pinned.Length == 1 ? pinned[0] : candidates.Length == 1 ? candidates[0] : null;
        if (choice == null) return Result(build, latest > reviewedVersion ? RuntimeFeedState.NewVersion : RuntimeFeedState.Unavailable, label, pageTag,
            "Several packages match this version and channel. The package needs review.");
        string tag = choice.Release.tag_name;
        if (latest > reviewedVersion) {
            var result = Result(build, RuntimeFeedState.NewVersion, label, tag,
                "The publisher has a newer package, but its file or SHA-256 could not be confirmed.");
            if (PublisherVersion(build, choice.Release, choice.Asset) == latest && Packages.Digest(choice.Release, choice.Asset) != null) {
                try { PublisherRuntimeInstall.Folder(build,choice.Release,choice.Asset); }
                catch (IOException) {
                    result.Detail="This version uses a package or version format the launcher cannot install.";
                    return result;
                }
                result.PublisherRelease = choice.Release;
                result.PublisherAsset = choice.Asset;
                result.Detail = "You can install this publisher build alongside your current version. It has not been tested by the launcher team.";
            }
            return result;
        }
        string digest = Packages.Digest(choice.Release, choice.Asset);
        if (pinned.Length != 1 || choice.Asset.size != build.Bytes ||
            (digest != null && !String.Equals(digest, "sha256:" + build.Sha, StringComparison.OrdinalIgnoreCase)))
            return Result(build, RuntimeFeedState.Replaced, label, tag,
                "The publisher changed the package for this version. The replacement needs review.");
        if (digest == null && HasChecksumDeclaration(choice.Release, choice.Asset))
            return Result(build, RuntimeFeedState.Unavailable, label, tag, "The publisher's checksum information couldn't be confirmed.");
        return Result(build, RuntimeFeedState.Current, label, tag, digest == null
            ? "The published filename and size match. The launcher verifies the file checksum when downloading."
            : "The published filename, size and SHA-256 match the reviewed package.");
    }

    static RuntimeFeedResult Result(CuratedBuild build, RuntimeFeedState state, string label, string tag, string detail) {
        return new RuntimeFeedResult { Source = build.Source, Gpu = build.Gpu, State = state, VersionLabel = label, Detail = detail,
            PageUrl = build.Source.Repository + "/releases" + (tag == null ? "" : "/tag/" + Uri.EscapeDataString(tag)) };
    }

    internal static Version PublisherVersion(CuratedBuild build, Release release, Asset asset) {
        if (build == null || release == null || release.draft || release.prerelease || release.assets == null ||
            String.IsNullOrEmpty(release.tag_name) || !build.Source.OwnsAsset(release, asset)) return null;
        string tag = TagVersion(build, release.tag_name);
        if (tag == null) return null;
        var version = AssetVersion(build, tag, asset.name);
        if (version == null) return null;
        var matches = release.assets.Where(a => build.Source.OwnsAsset(release, a) && AssetVersion(build, tag, a.name) == version).ToArray();
        return matches.Length == 1 && matches[0] == asset ? version : null;
    }

    static bool HasChecksumDeclaration(Release release, Asset asset) {
        if (!String.IsNullOrWhiteSpace(asset.digest)) return true;
        // Digest returns null for both missing and conflicting checksums. A hash on a line
        // naming this file means the publisher did supply checksum information for review.
        return (release.body ?? "").Split('\n').Any(line => line.IndexOf(asset.name, StringComparison.Ordinal) >= 0 &&
            Regex.IsMatch(line, @"\b[a-fA-F0-9]{64}\b"));
    }

    // Only full Windows packages on supported release channels qualify. Some repositories
    // publish Windows updates, Linux engines, low-spec variants and prereleases side by side.
    static string TagVersion(CuratedBuild build, string tag) {
        string adapter = build.Source.Adapter;
        string tagPattern = adapter == "ice-amd" ? @"(?:v\d{4}\.\d{2}\.\d{2}-)?amd-(" + Numeric + ")"
            : "v(" + Numeric + ")" + (adapter == "larpcity" && build.Gpu == "amd" ? "(?:-amd)?" : "");
        var match = Regex.Match(tag, @"\A" + tagPattern + @"\z", RegexOptions.CultureInvariant);
        return match.Success ? match.Groups[1].Value : null;
    }

    static Version AssetVersion(CuratedBuild build, string v, string name) {
        string adapter = build.Source.Adapter;
        switch (adapter) {
            case "leonida":
                try { v = LeonidaRuntime.Version(name); } catch (InvalidDataException) { return null; }
                break;
            case "larpcity":
                string prefix = "larp-v" + v;
                if (build.Gpu == "amd") {
                    if (name != prefix + "-windows-amd-FULL.zip" && name != prefix + "-amd-windows-amd-FULL.zip") return null;
                } else if (name != prefix + "-windows-FULL.zip" && name != prefix + "-windows-nvidia-FULL.zip") return null;
                break;
            case "dilih":
                if (name != "Larp-dilih-" + v + ".zip") return null;
                break;
            case "ice-amd":
                if (name != "larp-amd-" + v + ".zip" && name != "larp-amd-fix-" + v + ".zip") return null;
                break;
            case "zip":
                // The publisher began using Delusion.zip for the standard package.
                // Its 8 GB variant and GPU utility are distinct downloads.
                if (name != build.Name && !(build.Source.Id == "delusionfix" && name == "Delusion.zip")) return null;
                break;
            case "standalone":
                if (name != build.Name) return null;
                break;
            default: return null;
        }
        Version version;
        return Version.TryParse(v, out version) ? version : null;
    }

    static bool IsPossibleWindowsPackage(CuratedBuild build, string name) {
        string lower = name.ToLowerInvariant();
        if (!lower.EndsWith(".zip") && !lower.EndsWith(".7z") && !lower.EndsWith(".exe")) return false;
        if (Regex.IsMatch(lower, @"linux|macos|darwin|osx|arm64|aarch64|win32|x86(?![_-]64)|source|update|patch|symbols|debug|low[-_. ]?spec|8gb|installer|setup|shader|hotfix|tools?|gpu[-_ ]?fixer|example|plugin|(?:^|[-_. ])(?:src|alpha|beta|test|preview|nightly|rc)(?:[-_. 0-9]|$)")) return false;
        if (build.Source.HasChannels) {
            bool amd = lower.Contains("amd") || lower.Contains("radeon");
            if (build.Source.Adapter == "larpcity" && build.Gpu == "amd" && !amd) return false;
            if (build.Gpu == "nvidia" && amd || build.Gpu == "amd" && lower.Contains("nvidia") || lower.Contains("-arc")) return false;
        }
        return Regex.IsMatch(lower, @"windows|win[-_]?64|x64|runtime|larp|dilih|delusion|minixs|vodka|leonida");
    }
}
