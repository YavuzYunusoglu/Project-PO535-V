"""Batch runner and loopback-only agent session broker."""
import argparse
import csv
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime
from html import escape
from http.server import ThreadingHTTPServer, BaseHTTPRequestHandler
import json
import random
import secrets
import subprocess
import sys
import tempfile
import threading
from pathlib import Path

from engine import Game, Session

BASE = Path(__file__).resolve().parent


def encode(value):
    return json.dumps(value, ensure_ascii=False, allow_nan=False)


def save(path, value):
    temp = path.with_suffix(".tmp")
    temp.write_text(encode(value), encoding="utf-8")
    temp.replace(path)


class Batch:
    def __init__(self, game, count, seed, tutorial, directory, mode):
        self.directory = directory
        self.directory.mkdir(parents=True, exist_ok=False)
        self.sessions = [Session(game, seed+i, tutorial) for i in range(count)]
        self.mode = mode
        self.results = {}
        self.lock = threading.Lock()

    def finish(self, i):
        with self.lock:
            if i in self.results:
                return
            data = dict(agent=i+1, mode=self.mode, **self.sessions[i].report())
            save(self.directory / f"ajan-{i+1:02}.json", data)
            self.results[i] = data
            write_summary(self.directory, [self.results[k] for k in sorted(self.results)])
            print(f"Ajan {i+1} tamamlandı. {len(self.results)}/{len(self.sessions)}", flush=True)


def write_summary(directory, reports):
    with (directory / "kararlar.csv").open("w", newline="", encoding="utf-8-sig") as file:
        writer = csv.writer(file, delimiter=";")
        writer.writerow(["Ajan", "Gün", "Sıra", "Ad", "Testler", "Karar", "Hasta", "Doğru"])
        for r in reports:
            for x in r["characters"]:
                writer.writerow([r["agent"], x["day"], x["orderInDay"], x["name"],
                    " > ".join(t["test"] for t in x["tests"]), x["decision"], x["isDiseased"], x["correct"]])

    def table(headers, rows):
        def cells(tag, row):
            return "<tr>"+"".join(f"<{tag}>{escape(str(v))}</{tag}>" for v in row)+"</tr>"
        return "<div><table><thead>"+cells("th",headers)+"</thead><tbody>"+"".join(
            cells("td",row) for row in rows)+"</tbody></table></div>"

    html = """<!doctype html><html lang="tr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Sessiz Felç | Simülasyon</title><style>
:root{color-scheme:light dark;--accent:light-dark(#08675a,#7cdcc8);--line:light-dark(#cfdbd7,#43544f)}
body{font:16px/1.55 system-ui;max-width:1040px;margin:4vw auto;padding:0 20px}
h1,h2,summary{color:var(--accent);line-height:1.2}h2{margin:2rem 0 .7rem}
table{border-collapse:collapse;width:100%;font-size:.92rem;font-variant-numeric:tabular-nums}
th,td{text-align:left;padding:9px;border-bottom:1px solid var(--line)}
th{color:var(--accent)}div{overflow:auto}summary{cursor:pointer;padding:16px 0;font-weight:600}
details{border-bottom:1px solid var(--line)}small{letter-spacing:.12em}
</style><main><small>SESSİZ FELÇ / METİN SİMÜLASYONU</small><h1>Tur karşılaştırması</h1>"""
    if reports[0]["mode"]=="demo":
        html += "<p>Bu denemede kurallı botlar kullanıldı. Sonuçlar insan veya yapay zekâ oyuncuların başarı tahmini değildir.</p>"
    html += table(["Ajan","Tohum","Final","Hasta içeride","Sağlıklı içeride","Doğru","Test","Yayın"],
        ([r["agent"],r["seed"],r["ending"],f"{s['diseasedLetIn']} / {s['totalDiseased']}",
          s["healthyQuarantined"],f"{s['correctDecisions']} / {s['decisionsMade']}",s["totalTestsRun"],len(r["radio"])]
         for r in reports for s in [r["summary"]]))
    html += "<h2>Vaka sırasına göre hatalar</h2>"
    html += table(["Gün","Karakter","Hata","Serbest kalan hasta","İçerideki sağlıklı"],
        ([group[0]["day"],group[0]["name"],f"{sum(not v['correct'] for v in group)} / {len(group)}",
          sum(not v["correct"] and v["isDiseased"] for v in group),
          sum(v["decision"]=="quarantined" and not v["isDiseased"] for v in group)]
         for i in range(max(len(r["characters"]) for r in reports))
         for group in [[r["characters"][i] for r in reports if i < len(r["characters"])]]))
    for r in reports:
        html += f"<details><summary>Ajan {r['agent']} · Kararlar ve yayınlar</summary>"
        html += table(["Ad","Karar","Sonuç","Bulgular","Ajan notu"],
            ([x["name"],{"quarantined":"Karantina","arrested":"Tutuklama","released":"Serbest"}[x["decision"]],
              "Doğru" if x["correct"] else "Hata"," · ".join(t["result"] for t in x["tests"]),
              x["choices"][-1]["note"]] for x in r["characters"]))
        html += table(["Gün","Kanal","MHz","Anons"],([b["day"],b["station"],b["mhz"]," ".join(b["lines"])] for b in r["radio"]))
        html += "</details>"
    temp = directory / "rapor.tmp"
    temp.write_text(html+"</main></html>", encoding="utf-8")
    temp.replace(directory / "rapor.html")


class Broker(ThreadingHTTPServer):
    daemon_threads = False
    def __init__(self, batch, port=0):
        self.batch = batch
        self.keys = {secrets.token_urlsafe(32): i for i in range(len(batch.sessions))}
        self.locks = [threading.Lock() for _ in batch.sessions]
        super().__init__(("127.0.0.1", port), Handler)

    def process(self, token, req):
        if token not in self.keys:
            return 403, {"error":"Erişim reddedildi"}
        i = self.keys[token]
        with self.locks[i]:
            session = self.batch.sessions[i]
            if "action" in req:
                if type(req.get("step")) is not int or req["step"] != session.step:
                    return 409, {"error":"Eski adım. Görünümü yenileyin."}
                try:
                    session.act(req["action"], req.get("note",""))
                except ValueError as e:
                    return 400, {"error":str(e)}
            if session.phase == "end":
                self.batch.finish(i)
            return 200, session.view()


class Handler(BaseHTTPRequestHandler):
    def setup(self):
        super().setup()
        self.connection.settimeout(10)

    def log_message(self, *args):
        pass

    def do_POST(self):
        if self.path != "/play" or self.headers.get("Origin") or not self.headers.get("Authorization","").startswith("Bearer "):
            return self.send_error(403)
        try:
            self.connection.settimeout(10)
            length = int(self.headers.get("Content-Length","0"))
            if not 0 < length <= 8192:
                return self.send_error(400)
            req = json.loads(self.rfile.read(length))
            if not isinstance(req,dict):
                return self.send_error(400)
        except (ValueError, RecursionError):
            return self.send_error(400)
        status, result = self.server.process(self.headers["Authorization"][7:], req)
        data = encode(result).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type","application/json; charset=utf-8")
        self.send_header("Content-Length",str(len(data)))
        self.send_header("Cache-Control","no-store")
        self.end_headers()
        self.wfile.write(data)


def serve(batch):
    with Broker(batch) as server:
        print("Her ajana yalnız kendi bağlantı kodunu verin. Çıkış için Ctrl+C.")
        for key,i in server.keys.items():
            print(f"Ajan {i+1}   {server.server_port}.{key}",flush=True)
        server.timeout = .5
        while len(batch.results) < len(batch.sessions):
            server.handle_request()
        # Wait for all final replies before the process exits.
        for lock in server.locks:
            with lock:
                pass


def run_worker(batch, i, script, timeout):
    # A fresh Python process per agent. Only public observations cross stdin.
    with tempfile.TemporaryDirectory(prefix="sessiz-") as cwd:
        command = [sys.executable, "-X", "utf8", "-u", str(script)]
        if batch.mode == "demo":
            command.append(str(batch.sessions[i].seed))
        with subprocess.Popen(command, cwd=cwd, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                              text=True, encoding="utf-8") as p:
            def stop():
                if p.poll() is None:
                    p.kill()
            timer = threading.Timer(timeout, stop)
            timer.daemon = True
            timer.start()
            try:
                session = batch.sessions[i]
                while session.phase != "end":
                    if session.step >= 1000:
                        raise RuntimeError("1000 adım sınırı")
                    p.stdin.write(encode(session.view())+"\n")
                    p.stdin.flush()
                    line = p.stdout.readline(8193)
                    if not line or len(line)>8192:
                        raise RuntimeError(f"Ajan {i+1} yanıt vermedi veya yanıt çok uzun")
                    reply = json.loads(line)
                    session.act(reply["action"],reply.get("note",""))
                batch.finish(i)
            finally:
                timer.cancel()
                stop()


def main():
    parser = argparse.ArgumentParser(description="Sessiz Felç • çoklu ajan simülasyonu")
    parser.add_argument("mode",choices=["demo","serve","run"])
    parser.add_argument("-n","--agents",type=int,default=3)
    parser.add_argument("--seed",type=int,default=None)
    parser.add_argument("--skip-tutorial",action="store_true")
    parser.add_argument("--worker",type=Path,action="append",default=[])
    parser.add_argument("--timeout",type=int,default=1800,help="Ajan başına toplam saniye")
    args=parser.parse_args()
    if not 1 <= args.agents <= 64 or args.timeout < 1:
        parser.error("1–64 ajan ve pozitif süre seçin")
    workers = [s.resolve() for s in args.worker] if args.mode=="run" else [BASE/"demo_bot.py"]
    if args.mode=="run" and (not workers or any(not s.is_file() for s in workers)):
        parser.error("--worker dosya.py gerekli")
    directory=BASE/"sonuclar"/(datetime.now().strftime("%Y%m%d-%H%M%S-%f")+"-"+args.mode)
    batch=Batch(Game(),args.agents,args.seed if args.seed is not None else random.randrange(10**8),
                not args.skip_tutorial,directory,args.mode)
    print(directory,flush=True)
    if args.mode=="serve":
        serve(batch)
    else:
        with ThreadPoolExecutor(max_workers=args.agents) as pool:
            tasks=[pool.submit(run_worker,batch,i,workers[i%len(workers)],args.timeout) for i in range(args.agents)]
            for task in tasks:
                task.result()
    print(directory/"rapor.html")


if __name__=="__main__":
    main()
