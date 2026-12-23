"""Regression tests for the disposable local demo process. No real network, model or machine configuration."""
import contextlib
import io
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import Mock, call, patch

import local


class DemoTests(unittest.TestCase):
    def setUp(self):
        stack = contextlib.ExitStack()
        self.addCleanup(stack.close)
        self.model = Path(stack.enter_context(tempfile.TemporaryDirectory())) / "fixture.gguf"
        self.model.touch()
        self.params = [str(self.model), "crm-archive", "standard"]
        stack.enter_context(contextlib.redirect_stdout(io.StringIO()))
        stack.enter_context(contextlib.redirect_stderr(io.StringIO()))
        stack.enter_context(patch.object(local.shutil, "which", side_effect=lambda name: name))
        stack.enter_context(patch.dict(local.os.environ, {"LLAMA_SERVER": "llama-server"}))
        self.build = stack.enter_context(patch.object(local.subprocess, "run"))
        self.build.return_value.returncode = 0
        self.spawn = stack.enter_context(patch.object(local.subprocess, "Popen"))
        self.port = stack.enter_context(patch.object(local, "free_port", return_value=True))
        self.ready = stack.enter_context(patch.object(local, "ready", return_value=True))

    def test_list_does_not_start_or_probe_a_model(self):
        self.spawn.return_value.wait.return_value = 0
        self.assertEqual(local.main(["--list", "свет"]), 0)
        self.port.assert_not_called()
        self.ready.assert_not_called()
        self.assertEqual(self.spawn.call_count, 1)
        self.assertEqual(self.spawn.call_args.args[0][-2:], ["--list", "свет"])

    def test_occupied_port_does_not_contact_a_running_model(self):
        self.port.return_value = False
        self.assertEqual(local.main(self.params), 1)
        self.ready.assert_not_called()
        self.build.assert_not_called()
        self.spawn.assert_not_called()

    def test_bad_path_does_not_start_anything(self):
        self.model.unlink()
        self.assertEqual(local.main(self.params), 2)
        self.spawn.assert_not_called()

    def test_failed_build_does_not_start_model(self):
        self.build.return_value.returncode = 1
        self.assertEqual(local.main(self.params), 1)
        self.spawn.assert_not_called()

    def test_only_loopback_is_used_and_model_stops_even_after_normal_exit(self):
        server, chat = Mock(), Mock()
        self.spawn.side_effect = [server, chat]
        server.poll.return_value = None
        chat.wait.return_value = 0
        chat.poll.return_value = 0
        self.assertEqual(local.main(self.params), 0)
        self.assertEqual(self.spawn.call_count, 2)
        command = self.spawn.call_args_list[0].args[0]
        self.assertEqual(command[command.index("--host") + 1], "127.0.0.1")
        self.assertEqual(command[command.index("--port") + 1], "49387")
        self.assertIn("--no-webui", command)
        self.assertEqual(self.spawn.call_args_list[1].args[0][-2:], self.params[1:])
        self.ready.assert_called_once_with(server)
        server.terminate.assert_called_once()
        server.wait.assert_called_once_with(timeout=8)
        chat.terminate.assert_not_called()

    def test_interrupted_conversation_stops_both_children(self):
        server, chat = Mock(), Mock()
        self.spawn.side_effect = [server, chat]
        server.poll.return_value = chat.poll.return_value = None
        chat.wait.side_effect = [KeyboardInterrupt, 0]
        with self.assertRaises(KeyboardInterrupt):
            local.main(self.params)
        server.terminate.assert_called_once()
        chat.terminate.assert_called_once()
        chat.wait.assert_called_with(timeout=8)

    def test_model_stops_on_timeout_and_does_not_start_chat(self):
        server = self.spawn.return_value
        server.poll.return_value = None
        server.wait.side_effect = [subprocess.TimeoutExpired("llama-server", 8), 0]
        self.ready.return_value = False
        self.assertEqual(local.main(self.params), 1)
        self.assertEqual(self.spawn.call_count, 1)
        server.terminate.assert_called_once()
        server.kill.assert_called_once()
        self.assertEqual(server.wait.call_args_list, [call(timeout=8), call()])

    def test_interrupt_stops_our_model(self):
        server = self.spawn.return_value
        server.poll.return_value = None
        self.ready.side_effect = KeyboardInterrupt
        with self.assertRaises(KeyboardInterrupt):
            local.main(self.params)
        server.terminate.assert_called_once()
        server.wait.assert_called_once_with(timeout=8)
