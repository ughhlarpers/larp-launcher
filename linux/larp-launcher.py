#!/usr/bin/env python3
"""LARP launcher for Linux desktops."""
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import sys
import tempfile
import time
import uuid
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parent
DATA = Path(os.environ.get("XDG_DATA_HOME") or Path.home() / ".local/share") / "larp-launcher"
CACHE = Path(os.environ.get("XDG_CACHE_HOME") or Path.home() / ".cache") / "larp-launcher"
CONFIG = Path(os.environ.get("XDG_CONFIG_HOME") or Path.home() / ".config") / "larp-launcher/settings.json"
SAVES = ROOT / "saves"
PROTON = "LARP via Proton"
XMEM = "VIctory-xmem"
XMEM_APP = "io.github.tim_van_oudheusden.Xmemlauncher"
XMEM_GUIDE = "https://github.com/lobomfz/VIctory-xmem/blob/HEAD/launcher/README.md"
DEFAULTS = {"game": "", "runtime": str(ROOT / "runtime/larp.exe"), "resolution": "1920x1080", "mode": "windowed",
            "backend": PROTON}
READY = "pipelines: every queued one is made, the title gets its input"


def persist(settings):
    CONFIG.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(mode="w", dir=CONFIG.parent, delete=False) as tmp:
        json.dump(settings, tmp)
    os.replace(tmp.name, CONFIG)


def session_lock():
    import fcntl

    DATA.mkdir(parents=True, exist_ok=True)
    lock = (DATA / "session.lock").open("a")
    try:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except BlockingIOError:
        lock.close()
        raise ValueError("a game or preparation session is already running") from None
    return lock


def windows_path(path):
    return "Z:" + str(path.resolve()).replace("/", "\\")


def command(settings, action):
    if settings.get("backend") == XMEM:
        if action not in ("play", "setup"):
            raise ValueError("use Xmemlauncher to manage VIctory-xmem")
        flatpak = shutil.which("flatpak")
        if not flatpak:
            raise ValueError("install Flatpak first. Choose Install guide for instructions.")
        try:
            installed = subprocess.run([flatpak, "info", "--user", XMEM_APP],
                                       stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=5)
        except subprocess.TimeoutExpired:
            raise ValueError("Flatpak took too long to check the installation. Try again.") from None
        if installed.returncode:
            raise ValueError("Xmemlauncher is missing from your user Flatpaks. Choose Install guide to set it up.")
        args = [flatpak, "run", "--user", XMEM_APP]
        if action == "play":
            args.append("--play")
        return args, None, None
    runner = shutil.which("umu-run")
    if not runner:
        raise ValueError("install umu-launcher and ensure umu-run is on PATH")
    runtime = Path(settings["runtime"]).expanduser().resolve()
    game = Path(settings["game"]).expanduser().resolve()
    if not runtime.is_file() or runtime.name.lower() != "larp.exe":
        raise ValueError("select larp.exe from a complete runtime")
    if not game.is_file() or game.suffix.lower() != ".exe":
        raise ValueError("select your game executable")
    env = os.environ.copy()
    env.update(WINEPREFIX=str(DATA / "prefix"), LARP_GAME_DIR=windows_path(game.parent),
               LARP_DATA_DIR=windows_path(DATA / "data"), LARP_CACHE_DIR=windows_path(CACHE),
               LARP_RESOLUTION=settings["resolution"], LARP_DISPLAY_MODE=settings["mode"])
    args = [runner, str(runtime)]
    if action == "prepare":
        if not (runtime.parent / "larp-prewarm-v1.txt").is_file():
            raise ValueError("select the bundled prewarm runtime for offline preparation")
        args.append("prepare-pipelines")
    else:
        args.extend(["run", windows_path(game), "--console",
                     "series-s" if settings["resolution"] == "1280x720" else "series-x", "--execute"])
        if action == "warm":
            env["LARP_LOG"] = env.get("LARP_LOG", "warn") + ",larp_gpu::pipeline::make=info"
    return args, env, game.parent


def start(settings, action):
    args, env, cwd = command(settings, action)
    with session_lock() as lock:
        if settings.get("backend") != XMEM:
            CACHE.mkdir(parents=True, exist_ok=True)
        with (DATA / "session.log").open("wb") as log:
            # The supervisor keeps the shared lock and log alive across GUI restarts.
            return subprocess.Popen([sys.executable, str(Path(__file__).resolve()), "--supervise",
                                     str(lock.fileno()), *args], cwd=cwd, env=env,
                                    pass_fds=(lock.fileno(),), start_new_session=True,
                                    stdout=log, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL)


def install_save(settings, name):
    if settings.get("backend") == XMEM:
        raise ValueError("manage VIctory-xmem saves in its own setup")
    hashes = json.loads((ROOT / "save-hashes.json").read_text())
    if name not in hashes:
        raise ValueError("unknown debug save")
    config = Path(settings["game"]).expanduser().resolve().parent / "MicrosoftGame.config"
    title = next((n.text for n in ET.parse(config).getroot() if n.tag.split("}")[-1] == "TitleId"), "")
    if (title or "").strip().upper() != "7952987A":
        raise ValueError("these saves require title 7952987A")
    with session_lock(), (SAVES / name).open("rb") as source:
        if hashlib.sha256(source.read()).hexdigest() != hashes[name]:
            raise ValueError("debug save checksum mismatch")
        source.seek(0)
        folder = DATA / "data/7952987A"
        folder.mkdir(parents=True, exist_ok=True)
        live = folder / "saves"
        backup = folder / ("saves-backup-" + time.strftime("%Y%m%d-%H%M%S") + "-" + uuid.uuid4().hex[:6])
        with tempfile.TemporaryDirectory(dir=folder) as stage, zipfile.ZipFile(source) as archive:
            for entry in archive.infolist():
                path = PurePosixPath(entry.filename.replace("\\", "/"))
                if path.is_absolute() or ".." in path.parts or not path.parts or path.parts[0].lower() != "saves":
                    raise ValueError("unexpected save archive path")
                out = Path(stage, "saves", *path.parts[1:])
                if entry.filename.endswith(("/", "\\")):
                    out.mkdir(parents=True, exist_ok=True)
                else:
                    out.parent.mkdir(parents=True, exist_ok=True)
                    with archive.open(entry) as src, out.open("xb") as dst:
                        shutil.copyfileobj(src, dst)
            if live.exists():
                live.rename(backup)
            try:
                Path(stage, "saves").rename(live)
            except OSError:
                if backup.exists():
                    backup.rename(live)
                raise
        return backup if backup.exists() else None


def gui():
    import tkinter as tk
    from tkinter import filedialog, messagebox, ttk
    window = tk.Tk()
    window.title("larp")
    window.configure(bg="black")
    style = ttk.Style()
    style.theme_use("clam")
    style.configure(".", background="#121212", foreground="white", fieldbackground="#242424")
    style.map("TButton", background=[("active", "#444444")])
    style.map("TCombobox", fieldbackground=[("readonly", "#242424")], foreground=[("readonly", "white")])
    window.option_add("*TCombobox*Listbox.background", "#242424")
    window.option_add("*TCombobox*Listbox.foreground", "white")
    values = DEFAULTS.copy()
    try:
        values.update(json.loads(CONFIG.read_text()))
    except FileNotFoundError:
        pass
    except (ValueError, TypeError, OSError):
        messagebox.showwarning("settings", "could not read saved settings. using defaults.")
    if not Path(values["runtime"]).is_file() and Path(DEFAULTS["runtime"]).is_file():
        values["runtime"] = DEFAULTS["runtime"]
    if values["backend"] not in (PROTON, XMEM):
        values["backend"] = PROTON
    options = {k: tk.StringVar(value=values[k]) for k in DEFAULTS}
    view = ttk.Frame(window, padding=22)
    view.pack(fill="both", expand=True)
    view.columnconfigure(1, weight=1)
    ttk.Label(view, text="larp", font=("Sans", 34)).grid(row=0, columnspan=3, pady=8)
    ttk.Label(view, text="launch with").grid(row=1, column=0, sticky="w")
    selector = ttk.Combobox(view, state="readonly", values=(PROTON, XMEM), textvariable=options["backend"])
    selector.grid(row=1, column=1, sticky="w", padx=6, pady=4)
    proton = ttk.Frame(view)
    proton.grid(row=2, columnspan=3, sticky="ew")
    proton.columnconfigure(1, weight=1)
    for row, key in enumerate(("game", "runtime")):
        ttk.Label(proton, text=key).grid(row=row, column=0, sticky="w")
        ttk.Entry(proton, textvariable=options[key], width=48).grid(row=row, column=1, sticky="ew", padx=6, pady=4)
        def browse(k=key):
            path = filedialog.askopenfilename(title="select " + k, filetypes=[("executable", "*.exe"), ("all files", "*")])
            if path:
                options[k].set(path)
        ttk.Button(proton, text="browse", command=browse).grid(row=row, column=2)
    for row, key, choices in [(2, "resolution", ["1280x720", "1920x1080", "2560x1440"]),
                              (3, "mode", ["windowed", "borderless", "fullscreen"])]:
        ttk.Label(proton, text=key).grid(row=row, column=0, sticky="w")
        ttk.Combobox(proton, state="readonly", values=choices, textvariable=options[key]).grid(row=row, column=1, sticky="w", padx=6)
    try:
        with session_lock():
            initial_status = "ready"
    except ValueError as e:
        initial_status = str(e)
    status = tk.StringVar(value=initial_status)
    snapshot = lambda: {k: v.get() for k, v in options.items()}
    def launch(action):
        try:
            settings = snapshot()
            persist(settings)
            proc = start(settings, action)
            status.set("preparing pipelines…" if action == "prepare" else "starting session…")
            log = (DATA / "session.log").open(errors="replace")
            def poll():
                finished = proc.poll()
                for line in log.readlines():
                    if action == "warm" and READY in line:
                        status.set("ready to play")
                    elif action == "prepare" and re.search(r"records ·|pipeline jobs finished|no recordings yet", line):
                        status.set(line.strip())
                if finished is None:
                    window.after(500, poll)
                else:
                    log.close()
                    if finished:
                        status.set("session exited with code " + str(finished) + " · open session log")
                    elif action != "prepare":
                        status.set("session ended")
            poll()
        except (ValueError, OSError) as e:
            status.set(str(e))
    buttons = ttk.Frame(view)
    buttons.grid(row=5, columnspan=3, pady=12)
    ttk.Button(buttons, text="play", command=lambda: launch("play")).pack(side="left", padx=2)
    proton_actions = ttk.Frame(buttons)
    for label, action in [("warm up", "warm"), ("prepare pipelines", "prepare")]:
        ttk.Button(proton_actions, text=label, command=lambda a=action: launch(a)).pack(side="left", padx=2)
    xmem = ttk.Frame(view)
    xmem.grid(row=2, columnspan=3, sticky="w", pady=8)
    ttk.Label(xmem, text="Use Xmemlauncher to set up your VIctory checkout and game files once. "
                         "Play uses that setup and its own saves.", wraplength=420).pack(anchor="w")
    xmem_actions = ttk.Frame(buttons)
    ttk.Button(xmem_actions, text="open Xmemlauncher", command=lambda: launch("setup")).pack(side="left", padx=2)
    def open_guide():
        import webbrowser
        if not webbrowser.open(XMEM_GUIDE):
            status.set(XMEM_GUIDE)
    ttk.Button(xmem_actions, text="install guide", command=open_guide).pack(side="left", padx=2)
    def debug_save():
        path = filedialog.askopenfilename(initialdir=SAVES, title="choose a debug save", filetypes=[("bundled save", "*.zip")])
        if path and messagebox.askyesno("debug saves", "back up current saves and import " + Path(path).name + "?"):
            try:
                if Path(path).resolve().parent != SAVES.resolve():
                    raise ValueError("choose a save in the bundled saves folder")
                backup = install_save(snapshot(), Path(path).name)
                status.set("imported · backup in " + str(backup) if backup else "debug save imported")
            except (OSError, ValueError, ET.ParseError, zipfile.BadZipFile) as e:
                status.set(str(e))
    def show_log():
        log = DATA / "session.log"
        if log.is_file():
            try:
                subprocess.Popen(["xdg-open", str(log)])
            except OSError:
                status.set(str(log))
        else:
            status.set("launch a session to create its log")
    debug = ttk.Button(view, text="debug saves", command=debug_save)
    debug.grid(row=6, column=0)
    ttk.Button(view, text="open session log", command=show_log).grid(row=6, column=2)
    ttk.Label(view, textvariable=status, wraplength=510).grid(row=7, columnspan=3, pady=8)
    def switch_backend(event=None):
        if options["backend"].get() == XMEM:
            proton.grid_remove()
            debug.grid_remove()
            proton_actions.pack_forget()
            xmem.grid()
            xmem_actions.pack(side="left")
        else:
            xmem.grid_remove()
            xmem_actions.pack_forget()
            proton.grid()
            debug.grid()
            proton_actions.pack(side="left")
    selector.bind("<<ComboboxSelected>>", switch_backend)
    switch_backend()
    window.protocol("WM_DELETE_WINDOW", lambda: (persist(snapshot()), window.destroy()))
    window.mainloop()


if __name__ == "__main__":
    if sys.argv[1:2] == ["--supervise"]:
        # Keep the descriptor until the chosen runtime exits, even if the window closes.
        with os.fdopen(int(sys.argv[2]), "a"):
            sys.exit(subprocess.call(sys.argv[3:]))
    gui()
