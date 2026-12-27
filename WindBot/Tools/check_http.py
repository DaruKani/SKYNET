"""Loopback smoke checks for a locally built WindBot and a Standard card database."""

import argparse
import http.client
import json
import os
from pathlib import Path
import re
import socket
import subprocess
import tempfile
import time
import unittest
from urllib.parse import urlencode


class ServerChecks(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.log = tempfile.TemporaryFile()
        cls.addClassCleanup(cls.log.close)
        cls.server = subprocess.Popen(
            [*cls.command, "ServerMode=True", "ServerBindAddress=127.0.0.1", "ServerPort=0"],
            cwd=cls.runtime, stdout=cls.log, stderr=subprocess.STDOUT,
        )
        cls.addClassCleanup(cls.stop_server)
        deadline = time.monotonic() + 15
        while time.monotonic() < deadline:
            cls.log.seek(0)
            output = cls.log.read()
            match = re.search(rb"HTTP server listening on 127\.0\.0\.1:(\d+)", output)
            if match:
                cls.port = int(match[1])
                return
            if cls.server.poll() is not None:
                break
            time.sleep(0.05)
        raise RuntimeError("Cannot start the test server. " + output.decode(errors="replace")[-800:])

    @classmethod
    def stop_server(cls):
        if cls.server.poll() is None:
            cls.server.terminate()
            cls.server.wait(timeout=5)

    def request(self, path, status, method="GET"):
        connection = http.client.HTTPConnection("127.0.0.1", self.port, timeout=5)
        try:
            connection.request(method, path)
            response = connection.getresponse()
            body = response.read()
            self.assertEqual(response.status, status)
            self.assertEqual(response.getheader("Cache-Control"), "no-store")
            self.assertEqual(response.getheader("Content-Type"), "application/json; charset=utf-8")
            if method == "HEAD":
                self.assertEqual(body, b"")
                return int(response.getheader("Content-Length"))
            self.assertEqual(len(body), int(response.getheader("Content-Length")))
            return json.loads(body)
        finally:
            connection.close()

    def test_catalog(self):
        catalog = self.request("/bots.json", 200)
        self.assertEqual(catalog, self.request("/bots", 200))
        self.assertGreater(self.request("/bots.json", 200, "HEAD"), 0)
        entries = catalog["windbots"]
        decks = {bot["deck"]: bot for bot in entries}
        self.assertEqual(len(entries), len(decks))
        self.assertEqual(decks["Mituzi"]["format"], "rush")
        self.assertEqual(decks["Agents"]["format"], "standard")
        self.assertNotIn("Agents1103", decks)
        self.assertNotIn("RaiseMoon", decks)

    def test_launch_routes(self):
        with socket.create_server(("127.0.0.1", 0)) as host:
            host.settimeout(4)
            args = dict(name="Test", deck="Agents1103", host="127.0.0.1", port=host.getsockname()[1])
            query = "?" + urlencode(args)
            for path in ("/", "/runbot"):
                self.assertTrue(self.request(path + query, 200)["success"])
                with host.accept()[0] as client:
                    client.settimeout(4)
                    self.assertTrue(client.recv(1))
            self.request("/runbot" + query, 405, "HEAD")
            self.request("/bots.json", 405, "POST")
            self.request("/other" + query, 404)
            self.request("/runbot", 400)
            self.request("/runbot?" + urlencode({**args, "deck": "missing-executor"}), 404)
            for invalid in ("hand=4", "deckfile=other.ydk", "dialog=../secret", "seed=invalid"):
                self.assertFalse(self.request("/runbot" + query + "&" + invalid, 400)["success"])
            host.settimeout(0.25)
            with self.assertRaises(socket.timeout):
                host.accept()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--exe", type=Path, required=True)
    parser.add_argument("--database", type=Path, required=True)
    args = parser.parse_args()
    exe = args.exe.resolve(strict=True)
    ServerChecks.runtime = exe.parent
    ServerChecks.command = ([] if os.name == "nt" else ["mono"]) + [
        str(exe), "DbPath=" + str(args.database.resolve(strict=True)),
    ]
    unittest.main(argv=[__file__])
