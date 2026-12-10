"""Build the offline runtime-copy allowlist from the reviewed Windows release packages."""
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


def leonida_member(name, gpu):
    suffix = "-nv" if gpu == "nvidia" else ""
    if gpu not in {"nvidia", "amd"}:
        raise ValueError("Unknown Leonida engine")
    if name in {"larp" + suffix + ".exe", "SDL3.dll", "msvcp140.dll",
                "vcruntime140.dll", "vcruntime140_1.dll"}:
        return True
    allowed = {"D3D12" + suffix: {".dll"}, "shader-replace" + suffix: {".dxil", ".interface", ".views"},
               "dlss": {".dll"}, "fsr": {".dll"}}
    if gpu == "nvidia":
        allowed["streamline"] = {".dll", ".txt"}
    folder, _, file = name.partition("/")
    return "/" not in file and Path(file).suffix in allowed.get(folder, ())


def entries(row, archive):
    with archive.open("rb") as source:
        if archive.stat().st_size != int(row["bytes"]) or sha(source) != row["sha256"]:
            raise ValueError(f"{archive.name} differs from the reviewed archive")
    adapter = row["source"]
    if adapter == "minixs":
        if row["asset"] != "MiniXS.exe" or row["sha256"] != row["runtime_sha256"]:
            raise ValueError("MiniXS executable does not match its runtime receipt")
        yield f"{row['sha256']}\tMiniXS.exe\t{row['bytes']}\t{row['runtime_sha256']}\n"
        return
    with zipfile.ZipFile(archive) as package:
        root = ""
        runtime_name = "larp.exe"
        key = row["sha256"]
        if adapter == "vodka":
            runtime_name = "vodka.exe"
        else:
            names = (n.replace("\\", "/") for n in package.namelist())
            roots = [n[:-len("bin/larp.exe")] for n in names
                     if n == "bin/larp.exe" or n.endswith("/bin/larp.exe")]
            if len(roots) != 1:
                raise ValueError(f"{archive.name} must contain one runtime root")
            root = roots[0]
            if adapter == "ice-amd":
                runtime_name = "bin/larp.exe"
            elif adapter == "leonida":
                root += "bin/"
                runtime_name = "larp-nv.exe" if row["gpu"] == "nvidia" else "larp.exe"
                key = row["runtime_sha256"]  # Both engines share an archive.
        found = {}
        for entry in package.infolist():
            name = entry.filename.replace("\\", "/")
            if not name.startswith(root) or name.endswith("/"):
                continue
            relative = name[len(root):]
            if adapter == "vodka":
                shader = relative.startswith("shader-replace/") and Path(relative).suffix in {".dxil", ".interface", ".views"}
                if relative not in {"vodka.exe", "LICENSE"} and not shader:
                    continue
            elif adapter == "leonida":
                if not leonida_member(relative, row["gpu"]):
                    continue
            elif relative.startswith("bin/"):
                if adapter != "ice-amd":
                    relative = relative[len("bin/"):]
            elif adapter != "ice-amd" or relative not in {"options.ini", "bindings.ini"}:
                continue
            if (not all(re.fullmatch(r"[a-zA-Z0-9_+.-][a-zA-Z0-9_+ .-]*", s)
                        and not s.endswith((".", " ")) for s in relative.split("/"))
                    or relative.lower() in found or stat.S_ISLNK(entry.external_attr >> 16)):
                raise ValueError(f"Unexpected file path {relative!r}")
            with package.open(entry) as src:
                digest = sha(src)
            if relative.lower() == runtime_name and digest != row["runtime_sha256"]:
                raise ValueError(f"Runtime digest mismatch in {archive.name}")
            found[relative.lower()] = f"{key}\t{relative}\t{entry.file_size}\t{digest}\n"
        if runtime_name not in found:
            raise ValueError(f"Missing {runtime_name} in {archive.name}")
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
