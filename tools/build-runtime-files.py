"""Build the offline runtime-copy allowlist from the reviewed Windows archives."""
import csv
import gzip
import hashlib
import os
import re
import stat
import sys
import zipfile
from pathlib import Path


def sha(stream):
    digest = hashlib.sha256()
    for block in iter(lambda: stream.read(1024 * 1024), b""):
        digest.update(block)
    return digest.hexdigest()


def entries(row, archive):
    with archive.open("rb") as source:
        if archive.stat().st_size != int(row["bytes"]) or sha(source) != row["sha256"]:
            raise ValueError(f"{archive.name} differs from the reviewed archive")
    with zipfile.ZipFile(archive) as package:
        roots = [n[:-len("bin/larp.exe")] for n in package.namelist()
                 if n == "bin/larp.exe" or n.endswith("/bin/larp.exe")]
        if len(roots) != 1:
            raise ValueError(f"{archive.name} must contain one runtime")
        root = roots[0]
        found = {}
        for entry in package.infolist():
            if not entry.filename.startswith(root) or entry.is_dir():
                continue
            relative = entry.filename[len(root):]
            if relative.startswith("bin/"):
                if row["source"] != "ice-amd":
                    relative = relative[len("bin/"):]
            elif row["source"] != "ice-amd" or relative not in {"options.ini", "bindings.ini"}:
                continue
            if (not all(re.fullmatch(r"[a-zA-Z0-9_+.-][a-zA-Z0-9_+ .-]*", s)
                        and not s.endswith((".", " ")) for s in relative.split("/"))
                    or relative.lower() in found or stat.S_ISLNK(entry.external_attr >> 16)):
                raise ValueError(f"Unexpected file path {relative!r}")
            with package.open(entry) as src:
                digest = sha(src)
            if relative.lower() in {"larp.exe", "bin/larp.exe"} and digest != row["runtime_sha256"]:
                raise ValueError(f"Runtime digest mismatch in {archive.name}")
            found[relative.lower()] = f"{row['sha256']}\t{relative}\t{entry.file_size}\t{digest}\n"
        yield from (found[key] for key in sorted(found))


def main(folders):
    project = Path(__file__).resolve().parents[1]
    output = project / "RuntimeFiles.gz"
    with (project / "TestedBuilds.tsv").open(encoding="utf-8-sig", newline="") as manifest:
        rows = list(csv.DictReader(manifest, delimiter="\t"))
    lines = []
    for row in rows:
        archive = next((Path(d) / row["asset"] for d in folders if (Path(d) / row["asset"]).is_file()), None)
        if archive is None:
            raise ValueError(f"Missing {row['asset']}")
        lines.extend(entries(row, archive))
    with (project / "RuntimeLibraries.tsv").open(encoding="utf-8-sig", newline="") as libraries:
        for item in csv.DictReader(libraries, delimiter="\t"):
            path = next((Path(d) / item["archive"] for d in folders if (Path(d) / item["archive"]).is_file()), None)
            if not path:
                raise ValueError(f"Missing library archive {item['archive']}")
            with path.open("rb") as stream:
                if path.stat().st_size != int(item["archive_bytes"]) or sha(stream) != item["archive_sha256"]:
                    raise ValueError(f"Library archive digest mismatch: {path.name}")
            with zipfile.ZipFile(path) as library, library.open(item["member"]) as stream:
                if library.getinfo(item["member"]).file_size != int(item["member_bytes"]) or sha(stream) != item["member_sha256"]:
                    raise ValueError(f"Library digest mismatch: {item['member']}")
            lines.append(f"{item['build_sha256']}\t{item['target']}\t{item['member_bytes']}\t{item['member_sha256']}\n")
    with output.with_suffix(".tmp").open("wb") as target:
        with gzip.GzipFile(filename="", fileobj=target, mode="wb", mtime=0) as blob:
            blob.write("".join(lines).encode())
    os.replace(output.with_suffix(".tmp"), output)
    print(f"{len(lines)} reviewed files across {len(rows)} packages")


if __name__ == "__main__":
    main(sys.argv[1:])
