"""Check the Linux runtime chooser without starting a game or using a real Flatpak."""
import importlib.util
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

spec = importlib.util.spec_from_file_location("larp_launcher", Path(__file__).with_name("larp-launcher.py"))
launcher = importlib.util.module_from_spec(spec)
spec.loader.exec_module(launcher)


class RuntimeChoice(unittest.TestCase):
    def test_xmem_commands_use_the_user_flatpak(self):
        settings = {"backend": launcher.XMEM}
        app = "io.github.tim_van_oudheusden.Xmemlauncher"
        flatpak = "/usr/bin/flatpak"
        with patch.object(launcher.shutil, "which", return_value=flatpak) as which, \
             patch.object(launcher.subprocess, "run", return_value=subprocess.CompletedProcess([], 0)) as info:
            for action, extra in (("play", ["--play"]), ("setup", [])):
                with self.subTest(action=action):
                    args, env, cwd = launcher.command(settings, action)
                    self.assertEqual(args, [flatpak, "run", "--user", app, *extra])
                    self.assertIsNone(env)
                    self.assertIsNone(cwd)
                    which.assert_called_with("flatpak")
                    self.assertEqual(info.call_args.args[0], [flatpak, "info", "--user", app])

    def test_missing_flatpak_and_missing_app_point_to_install_guide(self):
        settings = {"backend": launcher.XMEM}
        with patch.object(launcher.shutil, "which", return_value=None), \
             self.assertRaisesRegex(ValueError, "install Flatpak.*Install guide"):
            launcher.command(settings, "play")
        with patch.object(launcher.shutil, "which", return_value="/usr/bin/flatpak"), \
             patch.object(launcher.subprocess, "run", return_value=subprocess.CompletedProcess([], 1)), \
             self.assertRaisesRegex(ValueError, "missing.*Install guide"):
            launcher.command(settings, "play")

    def test_xmem_excludes_proton_only_operations(self):
        settings = {"backend": launcher.XMEM}
        for action in ("warm", "prepare"):
            with self.subTest(action=action), self.assertRaisesRegex(ValueError, "Xmemlauncher"):
                launcher.command(settings, action)
        with self.assertRaisesRegex(ValueError, "VIctory-xmem saves"):
            launcher.install_save(settings, "dummy.zip")

    def test_existing_profile_uses_original_proton_settings(self):
        with tempfile.TemporaryDirectory() as temporary, \
             patch.object(launcher.shutil, "which", return_value="/usr/bin/umu-run") as which:
            folder = Path(temporary)
            game = folder / "game.exe"
            runtime = folder / "larp.exe"
            game.touch()
            runtime.touch()
            settings = {"game": str(game), "runtime": str(runtime), "resolution": "1280x720", "mode": "windowed"}
            args, env, cwd = launcher.command(settings, "play")
            which.assert_called_once_with("umu-run")
            self.assertEqual(args[:3], ["/usr/bin/umu-run", str(runtime.resolve()), "run"])
            self.assertIn("series-s", args)
            self.assertEqual(env["LARP_RESOLUTION"], "1280x720")
            self.assertEqual(cwd, folder.resolve())


if __name__ == "__main__":
    unittest.main()
