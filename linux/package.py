"""Pack the Linux distribution using the verified v0.4.0 runtime asset."""
import hashlib
from pathlib import Path
import sys
import tarfile
import tempfile
import zipfile


def package(runtime, output):
    here = Path(__file__).resolve().parent
    if hashlib.sha256(runtime.read_bytes()).hexdigest() != "ce28de590d43b3b180345f09a8a1c6bbe920097ecdbbf791a14e83cf137ffa02":
        raise ValueError("unexpected runtime archive digest")
    with tempfile.TemporaryDirectory() as directory, tarfile.open(output, "w:gz") as tar:
        extracted = Path(directory)
        with zipfile.ZipFile(runtime) as archive:
            for item in archive.infolist():
                name = item.filename.replace("\\", "/")
                if name.endswith("/"):
                    continue
                dest = extracted / name
                dest.parent.mkdir(parents=True, exist_ok=True)
                dest.write_bytes(archive.read(item))
        def metadata(member):
            member.mode = 0o755 if member.name.endswith("larp-launcher.py") else 0o644
            member.uid = member.gid = 0
            member.uname = member.gname = ""
            return member
        def add(file, relative):
            tar.add(file, "larp-launcher/" + relative, recursive=False, filter=metadata)
        for name in ("larp-launcher.py", "save-hashes.json", "README.md"):
            add(here / name, name)
        for file in sorted(extracted.rglob("*")):
            if file.is_file():
                add(file, "runtime/" + file.relative_to(extracted).as_posix())
        for file in sorted((here.parent / "saves").iterdir()):
            add(file, "saves/" + file.name)


if __name__ == "__main__":
    package(Path(sys.argv[1]), Path(sys.argv[2]))
