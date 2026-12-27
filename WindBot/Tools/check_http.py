"""Loopback smoke checks for a locally built WindBot and a Standard card database."""

import argparse
import base64
import http.client
import json
import os
from pathlib import Path
import re
import socket
import struct
import subprocess
import tempfile
import time
import unittest
from urllib.parse import urlencode

from Sync import rosters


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
            if status == 200:
                self.assertEqual(response.getheader("X-WindBot-DeckCode"), "1")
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
        self.assertEqual(decks["RaiseMoon"]["format"], "standard")
        self.assertIn("Yummy", decks)
        self.assertNotIn("Neko", decks)
        self.assertIn("Blue-Eyes_2025", decks)
        self.assertNotIn("BE2025", decks)
        self.assertIn("Shaddoll_2025", decks)
        self.assertNotIn("Shaddoll2025", decks)
        self.assertNotIn("DarkTimeWizard", decks)
        self.assertNotIn("TimeWizard", decks)
        self.assertIn("Kairyu-Shin", decks)
        self.assertNotIn("Umi", decks)
        self.assertIn("Level VIII", decks)
        self.assertNotIn("Lucky", decks)
        self.assertNotIn("Test", decks)
        self.assertNotIn("MokeyMokey", decks)

        # Discovery publishes only Normal registrations, including unrated specialty decks.
        roster = rosters._read(Path(__file__).resolve().parents[1] / "BotWrapper" / "bot.conf")
        for deck, bot in decks.items():
            with self.subTest(deck=deck):
                flags = roster.entries["deck:" + deck].flags
                rating = next((flag for flag in flags if re.fullmatch(r"AI_(?:LV|RD)\d+", flag)), None)
                if rating is None:
                    self.assertNotIn("aiLevel", bot)
                else:
                    self.assertEqual(bot["aiLevel"], int(rating[5:]))
                    self.assertEqual(bot["format"], "rush" if rating.startswith("AI_RD") else "standard")

    def assert_deck_packet(self, host, payload):
        with host.accept()[0] as client:
            client.settimeout(4)
            with client.makefile("rb") as stream:
                def packet():
                    size, = struct.unpack("<H", stream.read(2))
                    return stream.read(size)

                for opcode in (0x17, 0x10, 0x12):  # address, player, join
                    self.assertEqual(packet()[0], opcode)
                client.sendall(struct.pack("<HBIBBB", 8, 0x12, 0, 0, 1, 5))
                self.assertEqual(packet(), b"\x02" + payload)
                client.sendall(struct.pack("<HB", 1, 0x07))  # side change
                self.assertEqual(packet(), b"\x02" + payload)

    def test_deck_code(self):
        payload = struct.pack("<5i", 2, 1, 89631139, 23995346, 14558127)
        code = base64.b64encode(payload).decode()
        self.assertEqual(code, "AgAAAAEAAACjqVcF0iNuAa8j3gA=")
        with socket.create_server(("127.0.0.1", 0)) as host:
            host.settimeout(5)
            port = host.getsockname()[1]
            args = dict(name="Test", deck="Agents", host="127.0.0.1", port=port, chat="false")
            self.request("/runbot?" + urlencode({**args, "deckcode": code}), 200)
            self.assert_deck_packet(host, payload)
            cli = [*self.command, "Host=127.0.0.1", f"Port={port}", "Deck=Agents",
                   "Chat=False", "DeckFile=absent.ydk"]
            with subprocess.Popen([*cli, "DeckCode=" + code], cwd=self.runtime,
                                  stdout=self.log, stderr=subprocess.STDOUT) as child:
                try:
                    self.assert_deck_packet(host, payload)
                finally:
                    if child.poll() is None:
                        child.terminate()
            invalid = [payload[:-1], payload + b"\0", struct.pack("<3i", -1, 2, 89631139),
                       struct.pack("<3i", 1, 0, 2147483647), struct.pack("<3i", 1, 0, 23995346),
                       struct.pack("<4i", 2, 0, 23995346, 89631139),
                       struct.pack("<2i", 61, 0) + struct.pack("<i", 89631139) * 61]
            for value in ["", "?", *[base64.b64encode(b).decode() for b in invalid]]:
                self.request("/?" + urlencode({**args, "deckcode": value}), 400)
            result = subprocess.run([*cli, "DeckCode=?"], cwd=self.runtime, timeout=5,
                                    stdout=self.log, stderr=subprocess.STDOUT)
            self.assertNotEqual(result.returncode, 0)
            host.settimeout(0.25)
            with self.assertRaises(socket.timeout):
                host.accept()

    def test_renamed_decks(self):
        aliases = {
            "Blue-Eyes_2025": ("Blue-Eyes 2025", "BE2025"),
            "Shaddoll_2025": ("Shaddoll 2025", "Shaddoll2025"),
            "DarkTimeWizard": ("TimeWizard",),
            "Kairyu-Shin": ("Umi",),
        }
        for current, names in aliases.items():
            ydk = self.runtime / "Decks" / f"AI_{current}.ydk"
            main, side = ydk.read_text(encoding="utf-8-sig").split("!side")
            cards = [int(line) for line in main.splitlines() if line.strip().isdigit()]
            side_cards = [int(line) for line in side.splitlines() if line.strip().isdigit()]
            payload = struct.pack("<" + "i" * (2 + len(cards) + len(side_cards)),
                                  len(cards), len(side_cards), *cards, *side_cards)
            for deck in (current, *names):
                with self.subTest(deck=deck), socket.create_server(("127.0.0.1", 0)) as host:
                    host.settimeout(5)
                    args = dict(name="Test", deck=deck, host="127.0.0.1", port=host.getsockname()[1], chat="false")
                    self.request("/runbot?" + urlencode(args), 200)
                    self.assert_deck_packet(host, payload)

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
