"""Linux integration smoke test, using a substitute runner and isolated title data."""
import importlib.util
import os
from pathlib import Path
import sys
import tempfile
from unittest.mock import patch

script = Path(sys.argv[1]).resolve()
with tempfile.TemporaryDirectory() as tmp:
    root = Path(tmp)
    os.environ.update(XDG_DATA_HOME=tmp+"/data", XDG_CONFIG_HOME=tmp+"/config", XDG_CACHE_HOME=tmp+"/cache")
    spec = importlib.util.spec_from_file_location("launcher", script)
    app = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(app)
    game = root / "a game" / "example.exe"
    game.parent.mkdir()
    game.touch()
    game.with_name("MicrosoftGame.config").write_text("<Game><TitleId>7952987A</TitleId></Game>")
    runner = root / "umu-run"
    runner.write_text('#!/bin/sh\nprintf "%s\\n" "$@" "$WINEPREFIX" "$LARP_CACHE_DIR"\nsleep 0.3\n')
    runner.chmod(0o755)
    os.environ["PATH"] = tmp + ":" + os.environ["PATH"]
    settings = dict(app.DEFAULTS, game=str(game))
    assert Path(settings["runtime"]).is_file()
    for action in ("play", "warm", "prepare"):
        proc = app.start(settings, action)
        try:
            app.session_lock()
            raise AssertionError("accepted concurrent launch")
        except ValueError:
            pass
        assert proc.wait(timeout=10) == 0
        log = (app.DATA / "session.log").read_text().splitlines()
        assert ("prepare-pipelines" in log) if action == "prepare" else app.windows_path(game) in log
    for name in sorted(app.SAVES.glob("*.zip")):
        backup = app.install_save(settings, name.name)
        assert list((app.DATA / "data/7952987A/saves").rglob("manifest"))
        if backup:
            assert list(backup.rglob("manifest"))
    assert len(list(app.SAVES.glob("*.zip"))) == 11
    app.persist(settings)
    assert app.CONFIG.exists()
    import tkinter
    def smoke(window):
        window.update()
        assert window.winfo_viewable()
        if os.environ.get("LARP_SCREENSHOT"):
            import subprocess
            subprocess.run(["import", "-window", str(window.winfo_id()), os.environ["LARP_SCREENSHOT"]], check=True)
        window.destroy()
    if os.environ.get("LARP_SCREENSHOT"):
        app.persist(dict(settings, game="/games/americas/game_scarlett_master.exe"))
    with patch.object(tkinter.Tk, "mainloop", smoke):
        app.gui()
print("Linux GUI, runner arguments, session lock, prewarm, all 11 save imports and settings passed")
