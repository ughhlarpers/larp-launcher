"""Check a public GitHub or Forgejo Windows runtime package without running it.

Example (Python 3.10+):
  py -3 tools/check-runtime-source.py https://git.larpcity.xyz/larpcity/larp v1.3.0 larp-v1.3.0-windows-FULL.zip --defender

Outputs JSON. Exit 0 means the requested checks passed, 1 means a check failed
or the requested scan was inconclusive. A ZIP/PE check does not establish gameplay.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path, PureWindowsPath
import re
import stat
import struct
import subprocess
import sys
import tempfile
from urllib.parse import quote, urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener
from zipfile import ZipFile, BadZipFile


LIMIT = 4 * 1024**3


class HttpsRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        dest = urlsplit(newurl)
        if dest.scheme != "https" or not dest.hostname or dest.username is not None:
            raise ValueError("unsafe redirect during download")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def fetch(url):
    request = Request(url, headers={"User-Agent": "LARP-Launcher-source-review/1"})
    return build_opener(HttpsRedirect()).open(request, timeout=45)


def release_asset(args):
    site = urlsplit(args.repository.rstrip("/"))
    parts = site.path.strip("/").split("/")
    if (site.scheme != "https" or not site.hostname or site.username is not None
            or site.password is not None or site.query or site.fragment or len(parts) != 2
            or any(not re.fullmatch(r"[A-Za-z0-9_-][A-Za-z0-9._-]*", x) for x in parts)):
        raise ValueError("expected an HTTPS owner/repository URL")
    if not re.fullmatch(r"[A-Za-z0-9_.+-]+\.(zip|exe)", args.asset, re.I):
        raise ValueError("expected a ZIP or EXE filename")
    host = f"https://{site.netloc}"
    repo = "/".join(parts)
    api = "https://api.github.com" if site.netloc.lower() == "github.com" else host + "/api/v1"
    with fetch(f"{api}/repos/{repo}/releases/tags/{quote(args.tag, safe='')}") as reply:
        data = reply.read(4 * 1024**2 + 1)
    if len(data) > 4 * 1024**2:
        raise ValueError("release metadata exceeds size limit")
    release = json.loads(data)
    if release.get("draft") or release.get("tag_name") != args.tag:
        raise ValueError("release tag mismatch or unpublished draft")
    assets = [a for a in release.get("assets", []) if a.get("name") == args.asset]
    if len(assets) != 1:
        raise ValueError("expected exactly one named release asset")
    asset = assets[0]
    expected_url = f"{host}/{repo}/releases/download/{quote(args.tag, safe='')}/{quote(args.asset, safe='+')}"
    if asset["browser_download_url"] != expected_url or not 0 < asset["size"] <= LIMIT:
        raise ValueError("unexpected asset URL or declared size")
    pins = []
    digest = asset.get("digest") or ""
    if digest:
        if not re.fullmatch(r"sha256:[0-9a-fA-F]{64}", digest):
            raise ValueError("invalid API digest")
        pins.append(digest[7:].lower())
    body = release.get("body") or ""
    for line in body.splitlines():
        match = re.fullmatch(re.escape(args.asset) + r"[ \t]+([a-fA-F0-9]{64})", line.strip())
        if match:
            pins.append(match[1].lower())
    if args.sha256:
        pins.append(args.sha256.lower())
    if len(set(pins)) != 1 or not re.fullmatch(r"[a-f0-9]{64}", pins[0]):
        raise ValueError("missing, invalid or conflicting SHA-256; supply an independently reviewed --sha256 if needed")
    return asset, pins[0]


def inspect_image(stream, size, name):
    header = stream.read(64)
    if len(header) < 64 or header[:2] != b"MZ":
        raise ValueError("missing DOS header")
    offset = struct.unpack_from("<I", header, 60)[0]
    if not 64 <= offset <= size - 26:
        raise ValueError("invalid PE header offset")
    stream.seek(offset)
    pe = stream.read(26)
    characteristics = struct.unpack_from("<H", pe, 22)[0]
    if (pe[:6] != b"PE\x00\x00\x64\x86" or pe[24:26] != b"\x0b\x02"
            or not characteristics & 2 or characteristics & 0x2000):
        raise ValueError(f"{name} is not a Windows x64 executable image")
    stream.seek(0)
    digest = hashlib.sha256()
    for block in iter(lambda: stream.read(1024**2), b""):
        digest.update(block)
    return {"windows_x64": name, "runtime_sha256": digest.hexdigest()}


def inspect_zip(path, runtime=None):
    with ZipFile(path) as archive:
        entries = archive.infolist()
        if len(entries) > 50000 or sum(e.file_size for e in entries) > LIMIT:
            raise ValueError("ZIP exceeds inspection bounds")
        files, dirs, explicit_dirs, candidates = set(), set(), set(), []
        for entry in entries:
            parts = entry.orig_filename.replace("\\", "/").removesuffix("/").split("/")
            if any(not p or p.endswith((" ", ".")) or re.search(r'[<>:"|?*\x00-\x1f]', p)
                   or PureWindowsPath(p).is_reserved() for p in parts):
                raise ValueError("unsafe Windows path in ZIP")
            if stat.S_ISLNK(entry.external_attr >> 16) or entry.external_attr & 0x400:
                raise ValueError("linked entry in ZIP")
            name = "/".join(parts).casefold()
            parents = {"/".join(parts[:i]).casefold() for i in range(1, len(parts))}
            is_dir = entry.filename.endswith(("/", "\\"))
            if (parents & files or name in files or name in explicit_dirs
                    or (not is_dir and name in dirs)):
                raise ValueError("colliding Windows paths in ZIP")
            dirs.update(parents)
            if is_dir:
                dirs.add(name)
                explicit_dirs.add(name)
            else:
                files.add(name)
                if (name == runtime.casefold() if runtime else parts[-1].lower() == "larp.exe"):
                    candidates.append(entry)
        if len(candidates) != 1:
            raise ValueError(f"expected exactly one {runtime or 'larp.exe'}")
        entry = candidates[0]
        loc = entry.filename.replace("\\", "/")
        if runtime is None and not re.fullmatch(r"(?:[^/]+/)?(?:bin/)?larp\.exe", loc, re.I):
            raise ValueError("unexpected runtime layout")
        with archive.open(entry) as stream:
            result = inspect_image(stream, entry.file_size, loc)
        if archive.testzip() is not None:
            raise ValueError("ZIP integrity check failed")
        return {**result, "zip_entries": len(entries)}


def defender(path):
    if os.name != "nt":
        return "unavailable"
    paths = list((Path(os.environ["ProgramData"]) / "Microsoft/Windows Defender/Platform").glob("*/MpCmdRun.exe"))
    paths.append(Path(os.environ["ProgramFiles"]) / "Windows Defender/MpCmdRun.exe")
    programs = [p for p in paths if p.is_file()]
    if not programs:
        return "unavailable"
    exe = max(programs, key=lambda p: p.stat().st_mtime)
    result = subprocess.run([str(exe), "-Scan", "-ScanType", "3", "-File", str(path)],
                            capture_output=True, timeout=300)
    output = result.stdout.decode(errors="replace")
    if result.returncode == 0 and "found no threats" in output.lower() and path.exists():
        return "no threats reported"
    print(output[-2000:], file=sys.stderr)
    return f"not cleared: review Protection history and scan output (exit {result.returncode})"


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    for arg in ("repository", "tag", "asset"):
        parser.add_argument(arg)
    parser.add_argument("--sha256", help="expected SHA-256 from an independently reviewed source")
    parser.add_argument("--runtime", help="exact path within the ZIP, e.g. vodka.exe; default: locate larp.exe")
    parser.add_argument("--defender", action="store_true", help="scan the asset and, for ZIPs, the complete extracted folder")
    args = parser.parse_args()
    result = {"repository": args.repository, "tag": args.tag, "asset": args.asset,
              "defender": "not requested" if not args.defender else "not completed"}
    try:
        asset, expected = release_asset(args)
        with tempfile.TemporaryDirectory(prefix="larp-source-review-") as workspace:
            path = Path(workspace) / args.asset
            digest, size = hashlib.sha256(), 0
            with fetch(asset["browser_download_url"]) as response, path.open("xb") as out:
                while chunk := response.read(1024**2):
                    size += len(chunk)
                    if size > asset["size"]:
                        raise ValueError("download exceeds declared size")
                    digest.update(chunk)
                    out.write(chunk)
            result.update(bytes=size, sha256=digest.hexdigest())
            if size != asset["size"] or digest.hexdigest() != expected:
                raise ValueError("download size or SHA-256 mismatch")
            if args.defender:
                result["defender"] = defender(path)
                if not result["defender"].startswith("no threats reported"):
                    raise ValueError("requested Defender check was inconclusive or detected a threat")
            if path.suffix.lower() == ".exe":
                if args.runtime:
                    raise ValueError("--runtime applies only to ZIP files")
                with path.open("rb") as stream:
                    result.update(inspect_image(stream, size, args.asset))
            else:
                result.update(inspect_zip(path, args.runtime))
                if args.defender:
                    extracted = Path(workspace) / "extracted"
                    with ZipFile(path) as archive:
                        archive.extractall(extracted)
                    result["defender_extracted"] = defender(extracted)
                    if not result["defender_extracted"].startswith("no threats reported"):
                        raise ValueError("requested extracted-file scan was inconclusive or detected a threat")
        result["structural_check"] = "passed"
    except (OSError, ValueError, KeyError, TypeError, BadZipFile, RuntimeError, subprocess.SubprocessError) as exc:
        result["error"] = str(exc)
    print(json.dumps(result, indent=2))
    return int("error" in result)


if __name__ == "__main__":
    sys.exit(main())
