"""Refit a paused SkyStriker2026 session, then optionally compare on new reserved hands."""
import argparse
from concurrent.futures import ThreadPoolExecutor, as_completed
from contextlib import closing
import json
import os
from pathlib import Path
import random
import sqlite3

import sky2026_train as m


def opening(main, seed):
    cards = main.copy()
    random.Random(seed).shuffle(cards)
    return tuple(sorted(cards[:5])), tuple(sorted(cards[:6]))


def fresh_orders(main, used, count, seed):
    # Reject both a repeated opening five and a repeated nominal six. Cards
    # drawn, searched or shuffled by the actual duel can still differ.
    seen = {hand for old in used for hand in opening(main, old)}
    jobs = []
    for i in range(count):
        group = [k for k in m.TEST if m.LEVEL[k] == m.LEVELS[i % len(m.LEVELS)]]
        for _ in range(10000):
            hands = opening(main, seed)
            if seen.isdisjoint(hands):
                seen.update(hands)
                jobs.append(dict(seed=seed, deck=group[(i // len(m.LEVELS)) % len(group)]))
                seed += 2
                break
            seed += 2
        else:
            raise ValueError("No fresh opening available")
    return jobs


def freeze(session, out, manifest, main, count, seed, exclude):
    with m.exclusive(session), closing(sqlite3.connect((session / "history.db").as_uri() + "?mode=ro",
                                                      uri=True)) as db:
        db.execute("BEGIN")
        state = m.read_state(db)
        m.check(state["manifest"] == manifest and state["status"] in ("paused", "error", "finished"),
                "Use a stopped session with its original build and deck")
        rules, stats = m.fit_with_transfer(db)
        m.check(stats["orders"] > 0, "No completed training hands")
        used = {n for n, in db.execute("SELECT DISTINCT seed FROM games")}
        used.update(job["seed"] for job in state["jobs"])
        for previous in exclude:
            excluded = json.loads(previous.read_text(encoding="utf8"))
            m.check(excluded["manifest"]["orders"][m.NAME] == manifest["orders"][m.NAME],
                    "Different deck order in earlier evaluation")
            used.update(job["seed"] for job in excluded["jobs"])
        jobs = fresh_orders(main, used, count, seed)
        prior = m.folder(session, state["leader"]) / "rules.txt"
        m.check(m.host.digest(prior) == state["leaderHash"], "Damaged reference")
        plan = dict(manifest=manifest, leader=state["leader"], leaderHash=state["leaderHash"],
                    total=state["total"], round=state["round"], training=stats, tests=count, jobs=jobs,
                    candidate=m.sha("\n".join(rules)))
        # Folder 0 is a frozen copy of the comparison leader. Folder 1 is the offline trial.
        m.publish(out / "plan.json", json.dumps(plan, indent=2).encode())
        m.export(out, 0, prior.read_text(encoding="ascii").splitlines())
        m.export(out, 1, rules)
    print("Training orders", stats["orders"], "patterns", len(stats["groups"]),
          "additional keys", stats["expanded"], "rules", len(rules), flush=True)
    return plan


def evaluate(files, decks, out, plan, workers):
    for k in ("db", "script"):
        m.publish(out / "cache" / files[k].name, files[k].read_bytes())
    versions = (plan["leaderHash"], plan["candidate"])

    def run(job, arm):
        version = versions[arm]
        model = m.folder(out, arm) / "rules.txt"
        m.check(m.host.digest(model) == version, "Frozen model changed")
        path = out / "pairs" / f"{job['seed']}-{arm}.json"
        if not path.exists():
            row = m.play(files, decks, out, job["seed"], job["deck"], "wind26", model, version)
            m.publish(path, json.dumps(dict(job=job, arm=arm, row=row), indent=2).encode())
        record = json.loads(path.read_text())
        m.check(record["job"] == job and record["arm"] == arm and record["row"]["version"] == version,
                "Mismatched trial")
        return record["row"]

    with closing(sqlite3.connect(":memory:")) as db, ThreadPoolExecutor(max_workers=workers) as pool:
        m.database(db)
        pending = {pool.submit(run, j, arm): (j["seed"], arm) for j in plan["jobs"] for arm in (0, 1)}
        errors = []
        for i, future in enumerate(as_completed(pending), 1):
            try:
                m.put_game(db, *pending[future], future.result())
            except Exception as exc:
                errors.append((pending[future], str(exc)))
            if i % 10 == 0:
                print(i, "/", len(pending), "invalid", len(errors), flush=True)
        m.check(not errors, f"Incomplete pairs, retry same command: {errors[:5]}")
        result = m.summarize(db, plan)
        result["changes"] = []
        for job in plan["jobs"]:
            pair = m.games(db, job["seed"])
            if m.matched_change(pair):
                a, b = next((a, b) for a, b in zip(pair[0]["steps"], pair[1]["steps"]) if a != b)
                result["changes"].append(dict(**job, context=a["ctx"], prior=a["pick"], trial=b["pick"],
                                              results=[g["result"] for g in pair], otk=[g["otk"] for g in pair]))
        m.check(all(m.host.digest(f) == plan["manifest"]["hashes"][k] for k, f in files.items()),
                "Build or inputs changed during evaluation")
        m.publish(out / "result.json", json.dumps(result, indent=2).encode())
        write_report(out, result)
        print(json.dumps({k: v for k, v in result.items() if k not in ("training", "changes")}))


def write_report(out, result):
    from html import escape

    def table(headers, rows):
        cells = "".join(f"<th>{escape(h)}</th>" for h in headers)
        body = "".join("<tr>" + "".join(f"<td>{escape(str(x))}</td>" for x in row) + "</tr>"
                       for row in rows)
        return f"<div><table><thead><tr>{cells}</tr></thead><tbody>{body}</tbody></table></div>"

    def outcome(value, otk):
        return "OTK" if otk else {"win": "ชนะ", "loss": "แพ้", "draw": "เสมอ"}[value]

    groups = result["training"]["groups"]
    with closing(sqlite3.connect((out / "cache/cards.cdb").as_uri() + "?mode=ro&immutable=1", uri=True)) as db:
        def card(code):
            row = db.execute("SELECT name FROM texts WHERE id=?", (code,)).fetchone()
            return row[0] if row else str(code)

        learned = []
        for g in groups:
            board = "มีมอน" if g["monsters"] else "ไม่มีมอน"
            hand = ("มี" if g["linkage"] == "link" else "ไม่มี") + " Linkage · "
            hand += ("มี" if g["raye"] == "raye" else "ไม่มี") + " Raye"
            learned.append([g["site"], board, hand, card(g["default"]), card(g["choice"]),
                            g["orders"], len(g["contexts"])])
        changed = [[x["deck"], x["seed"], card(x["prior"]), card(x["trial"]),
                    *[outcome(r, k) for r, k in zip(x["results"], x["otk"])]]
                   for x in result["changes"]]
    levels = [[f"LV{k}", v["hands"], v["prior"], v["trial"], v["otk"], v["required"]]
              for k, v in result["byLevel"].items()]
    old, new = result["prior"], result["trial"]
    flag = "ผ่านเกณฑ์ขึ้นนำในการเทียบครั้งนี้" if result["ahead"] else "ยังไม่ผ่านเกณฑ์ขึ้นนำ"
    page = f"""<!doctype html><html lang="th"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1"><title>Sky Striker · ผลทดสอบ</title>
<style>body{{font:16px/1.6 'Leelawadee UI',sans-serif;color:#16334c;background:#eef4f7;margin:4% auto;
max-width:1140px;padding:0 16px}}header{{background:#122e47;color:white;padding:20px;border-radius:12px}}
h1{{font-size:26px;margin:0}}h2{{font-size:20px;margin-top:26px}}div{{overflow:auto}}table{{width:100%;
background:white;border-collapse:collapse}}td,th{{text-align:left;padding:10px;border-bottom:1px solid #d5e1ea}}
th{{background:#d9e8ef;white-space:nowrap}}a{{color:#006657}}</style>
<header><h1>Sky Striker 2026 · เทียบ {result['hands']} มือใหม่</h1>
ชนะ {old['wins']} → {new['wins']}　·　OTK เทิร์น 2 จาก {old['otk']} → {new['otk']}　·　{flag}</header>
<p>ใช้มือเริ่มต้นตามลำดับเด็คเดียวกันทั้งสองรุ่น ผลสุ่มในเกมอาจต่างกัน ยังไม่มีการติดตั้งรุ่นทดลอง</p>
{table(["ระดับ","มือ","ชนะเดิม","ชนะใหม่","OTK ใหม่","เป้าชนะ"],levels)}
<h2>รูปแบบที่เรียนจาก {result['training']['orders']} มือฝึก</h2>
<p>ตารางนี้สรุปเงื่อนไขหลัก ก่อนใช้จริงยังตรวจสถานการณ์ย่อยและตัวเลือกที่มีให้เลือก</p>
{table(["จุดเลือก","ฝั่งตรงข้าม","มือเรา","เดิม","ทดลอง","มือฝึก","เงื่อนไขย่อย"],learned)}
<h2>เปลี่ยนการเลือกที่จุดเดียวกัน {result['matchedChanges']} มือ</h2>
<p>เฉพาะคู่ที่เดินมาถึงตัวเลือกเดียวกัน ชนะสุทธิ {result['matchedWinDelta']:+d} · OTK สุทธิ {result['matchedOtkDelta']:+d}</p>
{table(["คู่สอบ","Seed","เลือกเดิม","เลือกใหม่","ผลเดิม","ผลใหม่"],changed)}
<p><a href="plan.json">แผนทดสอบ</a> · <a href="result.json">ผลฉบับเต็ม</a> ·
<a href="rounds/00001/SkyStriker2026Executor.cs">C# รุ่นทดลอง</a></p></html>"""
    m.publish(out / "Review.html", page.encode("utf8"), mutable=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--session", type=Path, default=m.DEFAULT_OUTPUT)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--game", type=Path, default=Path(os.environ.get("MDPRO4_ROOT", "D:/Games/MDPro4")))
    parser.add_argument("--pairs", type=int, default=0, help="0 only refits. Use a multiple of 10 to run duels.")
    parser.add_argument("--seed", type=int, default=1702000011)
    parser.add_argument("--workers", type=int, default=6)
    parser.add_argument("--exclude-plan", action="append", type=Path, default=[])
    args = parser.parse_args()
    m.check(0 <= args.pairs <= 500 and args.pairs % 10 == 0 and 1 <= args.workers <= 10
            and 1 <= args.seed < 2000000000, "Invalid evaluation options")
    session, out = args.session.resolve(), args.out.resolve()
    m.check(session != out and session not in out.parents and out not in session.parents,
            "Use a separate review folder")
    m.check((session / "history.db").is_file() and not (out / "history.db").exists(), "Invalid folders")
    files, decks, manifest = m.inputs(args.game.resolve())
    out.mkdir(parents=True, exist_ok=True)
    with m.exclusive(out):
        plan = freeze(session, out, manifest, decks[m.NAME][0], args.pairs, args.seed, args.exclude_plan)
        if args.pairs:
            evaluate(files, decks, out, plan, args.workers)


if __name__ == "__main__":
    main()
