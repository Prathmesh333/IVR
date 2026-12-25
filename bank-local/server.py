"""Local-only fictional bank IVR tools and Marathi speech renderer."""
import argparse
import csv
from contextlib import closing
import hashlib
import json
from pathlib import Path
import sqlite3
import threading
import hr_menu
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from neural_tts import IndicMarathiTTS, MODEL_REVISION, VOICE

ROOT = Path(__file__).resolve().parent
DB = ROOT / "bank.sqlite3"
CACHE = ROOT / "cache"
LOCK = threading.Lock()
SYNTH = None
REDIS = None
MENU = "bank"

PROMPTS = {
    "main": "नमस्कार. स्थानिक बँक प्रात्यक्षिक सेवेमध्ये आपले स्वागत आहे. शिल्लक तपासण्यासाठी एक दाबा. खात्याची स्थिती जाणून घेण्यासाठी दोन दाबा. व्यवहाराची माहिती ऐकण्यासाठी तीन दाबा. खातेदाराचे नाव ऐकण्यासाठी चार दाबा. प्रात्यक्षिक खाते निवडण्यासाठी पाच दाबा. पुन्हा ऐकण्यासाठी हॅश दाबा. कॉल संपवण्यासाठी नऊ दाबा.",
    "invalid": "आपली निवड समजली नाही. कृपया पुन्हा प्रयत्न करा.",
    "timeout": "कोणतीही निवड मिळाली नाही. कृपया पर्याय निवडा.",
    "goodbye": "आमच्या प्रात्यक्षिक सेवेशी संपर्क केल्याबद्दल धन्यवाद. नमस्कार.",
    "unknown": "या प्रात्यक्षिकासाठी खात्याची माहिती उपलब्ध नाही. कृपया एकशे एक, एकशे दोन किंवा एकशे तीन या स्थानिक खात्यापैकी एक वापरा.",
}

def init_db():
    with closing(sqlite3.connect(DB)) as db, db:
        db.execute("CREATE TABLE IF NOT EXISTS customers (extension TEXT PRIMARY KEY, name TEXT, balance_paise INTEGER, status TEXT)")
        db.execute("CREATE TABLE IF NOT EXISTS transactions (id INTEGER PRIMARY KEY, extension TEXT, amount_paise INTEGER, kind TEXT)")
        db.executemany("INSERT OR IGNORE INTO transactions VALUES (?,?,?,?)", [
            (1, "101", 50000, "credit"), (2, "102", 125000, "debit"), (3, "103", 25000, "credit")])
        if not db.execute("SELECT 1 FROM customers LIMIT 1").fetchone():
            with (ROOT / "customers.csv").open(encoding="utf-8-sig", newline="") as f:
                db.executemany("INSERT INTO customers VALUES (:extension,:name,:balance_paise,:status)", csv.DictReader(f))

def customer_lookup(extension):
    with closing(sqlite3.connect(DB)) as db:
        db.row_factory = sqlite3.Row
        row = db.execute("SELECT * FROM customers WHERE extension=?", (str(extension),)).fetchone()
        return dict(row) if row else None

def get_balance(customer):
    return customer["balance_paise"]

def get_status(customer):
    return customer["status"]

def get_transactions(customer):
    with closing(sqlite3.connect(DB)) as db:
        db.row_factory = sqlite3.Row
        return [dict(r) for r in db.execute(
            "SELECT amount_paise, kind FROM transactions WHERE extension=? ORDER BY id DESC LIMIT 1",
            (customer["extension"],))]

def money(paise):
    rupees, remainder = divmod(int(paise), 100)
    return f"{rupees} रुपये" + (f" आणि {remainder} पैसे" if remainder else "")

def step(state, digit, caller):
    state = state if isinstance(state, str) and (state in ("main", "select") or state in ("account:101", "account:102", "account:103")) else "main"
    if digit == "9":
        return {"state": "end", "prompt": PROMPTS["goodbye"]}
    if state == "select":
        if digit in ("1", "2", "3"):
            selected = "10" + digit
            return {"state": "account:" + selected, "prompt": "प्रात्यक्षिक खाते निवडले आहे. " + PROMPTS["main"]}
        return {"state": "select", "prompt": "खाते एकशे एक निवडण्यासाठी एक दाबा. एकशे दोन साठी दोन दाबा. एकशे तीन साठी तीन दाबा. मुख्य मेनूसाठी हॅश दाबा."} if digit != "#" else {"state": "main", "prompt": PROMPTS["main"]}
    if digit == "5":
        return {"state": "select", "prompt": "खाते एकशे एक निवडण्यासाठी एक दाबा. एकशे दोन साठी दोन दाबा. एकशे तीन साठी तीन दाबा. मुख्य मेनूसाठी हॅश दाबा."}
    if digit is None or digit == "#":
        return {"state": state, "prompt": PROMPTS["main"]}
    if digit not in ("1", "2", "3", "4"):
        return {"state": "main", "prompt": PROMPTS["invalid"] + " " + PROMPTS["main"]}
    customer = customer_lookup(state.split(":")[1] if state.startswith("account:") else caller)
    if not customer:
        return {"state": state, "prompt": "प्रात्यक्षिक खाते निवडण्यासाठी पाच दाबा. " + PROMPTS["main"]}
    if digit == "1":
        reply = "आपली प्रात्यक्षिक शिल्लक " + money(get_balance(customer)) + " आहे."
    elif digit == "2":
        status = {"active": "सक्रिय", "review": "तपासणी सुरू आहे"}.get(get_status(customer), "उपलब्ध नाही")
        reply = "आपल्या प्रात्यक्षिक खात्याची स्थिती " + status + " आहे."
    elif digit == "3":
        rows = get_transactions(customer)
        if not rows:
            reply = "प्रात्यक्षिक व्यवहार उपलब्ध नाही."
        else:
            tx = rows[0]
            kind = "जमा" if tx["kind"] == "credit" else "खर्च"
            reply = "शेवटचा प्रात्यक्षिक " + kind + " व्यवहार " + money(tx["amount_paise"]) + " आहे."
    else:
        reply = "प्रात्यक्षिक खातेदाराचे नाव " + customer["name"] + " आहे."
    return {"state": state, "prompt": reply + " मुख्य पर्याय पुन्हा ऐकण्यासाठी हॅश दाबा."}

def render(text):
    global SYNTH
    key = hashlib.sha256((f"indic-mr-{MODEL_REVISION}-{VOICE}-8k-v2:" + text).encode()).hexdigest()
    path = CACHE / (key + ".raw")
    with LOCK:
        if REDIS:
            try:
                hit = REDIS.get("ivr:" + key)
                if hit:
                    return hit
            except Exception:
                pass
        if path.exists():
            pcm = path.read_bytes()
        else:
            if SYNTH is None:
                SYNTH = IndicMarathiTTS()
            pcm = SYNTH.render(text)
            CACHE.mkdir(exist_ok=True)
            path.write_bytes(pcm)
        if REDIS:
            try:
                REDIS.setex("ivr:" + key, 86400, pcm)
            except Exception:
                pass
        return pcm

class Handler(BaseHTTPRequestHandler):
    def send(self, status, body, content_type):
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path == "/health":
            self.send(200, b'{"ok":true}', "application/json")
        else:
            self.send(404, b"{}", "application/json")

    def do_POST(self):
        try:
            size = int(self.headers.get("Content-Length", "0"))
            if size <= 0 or size > 8192:
                raise ValueError("Invalid request size")
            data = json.loads(self.rfile.read(size))
            if self.path == "/step":
                handler = hr_menu.step if MENU == "hr" else step
                result = handler(data.get("state", "main"), data.get("digit"), data.get("caller", ""))
                self.send(200, json.dumps(result, ensure_ascii=False).encode(), "application/json")
            elif self.path == "/verify" and MENU == "hr":
                valid = hr_menu.verify_code(data.get("caller", ""), data.get("code", ""))
                employee_id = hr_menu.IDENTITIES.get(data.get("caller", ""))
                result = {"ok": valid, "state": "verified:" + employee_id if valid else "pin_error"}
                self.send(200, json.dumps(result).encode(), "application/json")
            elif self.path == "/audio":
                text = data.get("text", "")
                if not isinstance(text, str) or not 1 <= len(text) <= 2000:
                    raise ValueError("Invalid text")
                self.send(200, render(text), "application/octet-stream")
            else:
                self.send(404, b"{}", "application/json")
        except (ValueError, KeyError, TypeError):
            self.send(400, b'{"error":"invalid request"}', "application/json")
        except Exception as ex:
            print("Request failed:", type(ex).__name__, flush=True)
            self.send(503, b'{"error":"service unavailable"}', "application/json")

    def log_message(self, fmt, *args):
        pass

def main():
    global REDIS, MENU, SYNTH
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=8082)
    parser.add_argument("--redis", help="Optional Redis URL, e.g. redis://127.0.0.1:6379/0")
    parser.add_argument("--menu", choices=("bank", "hr"), default="bank")
    args = parser.parse_args()
    MENU = args.menu
    if args.redis:
        import redis
        REDIS = redis.Redis.from_url(args.redis, socket_connect_timeout=1, socket_timeout=1)
    if MENU == "hr":
        hr_menu.init_db()
    else:
        init_db()
    SYNTH = IndicMarathiTTS()
    if MENU == "hr":
        render(hr_menu.MAIN)
        render(hr_menu.PIN_PROMPT)
    else:
        render(PROMPTS["main"])
    print(f"Local {MENU} tools and Marathi TTS at http://127.0.0.1:{args.port}", flush=True)
    ThreadingHTTPServer(("127.0.0.1", args.port), Handler).serve_forever()

if __name__ == "__main__":
    main()
