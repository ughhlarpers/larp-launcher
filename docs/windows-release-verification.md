# Windows release verification

Treat **what was built**, **what was scanned**, **what was gameplay-tested**, and **what is signed** as separate claims. An attestation records the origin of specific bytes; an exact hash detects a change relative to the trusted manifest. Neither proves a file is safe.

## Build and verify

1. Use a clean, reviewed commit with the Windows runner in **Windows launcher verification**. Pull requests compile and check hashes without uploading an artifact or receiving signing permissions. For a candidate from the repository's default branch, manually enable the workflow's **attest** option. This creates an Actions artifact, not a public GitHub Release or PortWatch update.
2. Download the candidate and compare against its checksum list. Verify GitHub's attestation for the EXE as well. A CI candidate is a plain build, not Authenticode signing. If a release uses another binary (e.g. a signed executable, or one with a custom Discord app ID), attest and hash **that final artifact** in its trusted build/signing pipeline; do not claim the CI candidate's attestation covers it.
3. Stage only intended distributables. Keep launcher EXE, any installer, optional ZIPs, runtimes, and mods distinct. Include exact SHA-256 for every published download and separate provenance for each publisher's components where available. Review bundled contents and third-party notices. No game files, user profiles, credentials, saves, debug logs, gameplay caches, or local paths in the package.
4. Scan **the exact bytes to be distributed** individually in a clean Windows environment with current Defender definitions. Keep protection on; do not add exclusions. Check Protection History and confirm nothing was quarantined or altered and hashes still agree afterward. Record the engine and signature versions, UTC date, file/hash, and result per asset. If Defender is unavailable, an alert is unresolved, or a file was changed by remediation, do not describe it as a verified clean result. A ZIP test is not a test of every DLL inside it.
5. Smoke-test the final staged EXE (and installer if applicable) from first run; report gameplay compatibility separately by runtime/game version, OS/GPU and mod version. Preserve a last-known-good package. Publish only after the documented checks; a manual CI run does not publish.

Offline verification of a complete staged folder:

```powershell
.\tools\ReleaseHashes.ps1 -Directory .\staged -Required LarpLauncher.exe,larp-launcher-script.zip,nvidia-profile.zip,SECURITY-REVIEW.txt,VERIFICATION.txt
gh attestation verify .\staged\LarpLauncher.exe --repo ughhlarpers/larp-launcher --signer-workflow ughhlarpers/larp-launcher/.github/workflows/windows-verification.yml
```

Use the required names that actually apply to the release. For a new staged manifest, pass `-Create -Asset <explicit names>`; creation never replaces an existing manifest. The verifier checks declared files and required names, not undeclared files. Compare the selected upload list with the staged manifest. The `gh` command separately verifies provenance (requires GitHub access); it does not inspect contents or sign the binary.

## Handle a suspected false positive

- Record the **exact** asset name, SHA-256, publisher/release link, vendor, detection name, UTC time and public report URL if one already exists. Check whether the report refers to the launcher, optional wrapper/installer, compressed package or a separate mod/runtime file. Do not extrapolate across hashes.
- Pause distribution of the flagged asset until reviewed. Compare it with the reviewed build and expected source, signatures, and package inventory. Treat an unexplained mismatch or suspicious behavior as a release blocker, not a false positive.
- For a verified matching asset and suspected error, use the [Microsoft developer submission portal](https://www.microsoft.com/en-us/wdsi/filesubmission) for Defender or [VirusTotal's vendor contacts](https://docs.virustotal.com/docs/contributors) for other engines. VirusTotal shows engine verdicts; the engine vendor owns the verdict ([guidance](https://docs.virustotal.com/docs/false-positive)). For a user report, request the detection name and hash first, not their whole download or logs. Get approval before sending any file to an external service.
- Report SmartScreen reputation separately from Defender malware detection. Microsoft documents [how signing and SmartScreen reputation differ](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation). Signing identifies the publisher; it does not eliminate all warnings or establish that a mod is safe. Document unresolved results and vendor replies without telling users to bypass protection.

### Existing evidence

The public 0.8.7 verification record reports a clean local Defender scan of that staged executable and optional files, not a VirusTotal result. The four detections recorded on 0.6.1 in [SCAN-RESULTS-0.6.1.txt](SCAN-RESULTS-0.6.1.txt) were unresolved. Neither record applies to a new artifact, and neither establishes how another launcher's release scans.

## Mod catalog labels

Use **Hash verified**, **Publisher signature verified** where applicable, **Tested on [build, mod version, OS/GPU]**, and **Scanned [date, engines]** as separate fields. Mark missing evidence as **Not tested**, **Not scanned** or **Unsigned**. Before promoting an update, reevaluate the exact new version, its publisher, license, conflicts, and compatible build list. Retain the previous reviewed version for rollback; never silently swap an executable payload under an existing version.
