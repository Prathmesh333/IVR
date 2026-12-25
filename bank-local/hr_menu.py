"""First-level payroll and HR demo using fictional SQLite records."""
from contextlib import closing
from pathlib import Path
import json
import sqlite3
from datetime import date
import hashlib
import hmac

ROOT = Path(__file__).resolve().parent
DB = ROOT / "hr-demo-v2.sqlite3"
IDENTITIES = json.loads((Path(__file__).resolve().parent / "identities.json").read_text(encoding="utf-8"))
ACCESS_HASHES = json.loads((ROOT / "demo-access-hashes.json").read_text(encoding="utf-8"))
PIN_PROMPT = "कृपया चार अंकी प्रात्यक्षिक प्रवेश कोड दाबा. आपला खरा एटीएम पिन वापरू नका."
MAIN = "नमस्कार. पेरोल आणि एच आर सहाय्य सेवेत आपले स्वागत आहे. अटेंडन्स आणि रजेसंबंधित माहितीसाठी एक दाबा. ओव्हरटाईमसंबंधित माहितीसाठी दोन दाबा. पगार आणि पेरोलसंबंधित माहितीसाठी तीन दाबा. विविध रिपोर्ट्ससंबंधित माहितीसाठी चार दाबा. कर्मचाऱ्यांची माहिती आणि बेसिक सॅलरी अपडेट करण्यासाठी पाच दाबा. तांत्रिक अडचणींसाठी सहा दाबा. आमच्या प्रतिनिधीशी बोलण्यासाठी शून्य दाबा. हे पर्याय पुन्हा ऐकण्यासाठी नऊ दाबा."
ORIGINAL_WAV = Path(__file__).resolve().parent.parent / "ivr_audio_pack/wav_telephony_8khz/01_main_menu/main_menu.wav"

def init_db():
    with closing(sqlite3.connect(DB)) as db, db:
        db.execute("PRAGMA foreign_keys=ON")
        db.execute("""CREATE TABLE IF NOT EXISTS employees (
            id TEXT PRIMARY KEY, name TEXT NOT NULL, department TEXT NOT NULL, role TEXT NOT NULL)""")
        db.execute("""CREATE TABLE IF NOT EXISTS monthly_records (
            employee_id TEXT NOT NULL REFERENCES employees(id), period TEXT NOT NULL,
            present_days INTEGER NOT NULL CHECK(present_days >= 0),
            leave_days INTEGER NOT NULL CHECK(leave_days >= 0),
            overtime_hours INTEGER NOT NULL CHECK(overtime_hours >= 0),
            basic_salary INTEGER NOT NULL CHECK(basic_salary >= 0),
            payroll_status TEXT NOT NULL, report_status TEXT NOT NULL, system_status TEXT NOT NULL,
            PRIMARY KEY(employee_id, period))""")
        db.execute("""CREATE TABLE IF NOT EXISTS requests (
            id INTEGER PRIMARY KEY, employee_id TEXT, kind TEXT, created_at TEXT DEFAULT CURRENT_TIMESTAMP)""")
        if not db.execute("SELECT 1 FROM employees LIMIT 1").fetchone():
            period = date.today().strftime("%Y-%m")
            for e in json.loads((ROOT / "hr-seed.json").read_text(encoding="utf-8")):
                db.execute("INSERT INTO employees VALUES (?,?,?,?)",
                           (e["id"], e["name"], e["department"], e["role"]))
                db.execute("INSERT INTO monthly_records VALUES (?,?,?,?,?,?,?,?,?)",
                           (e["id"], period, e["present_days"], e["leave_days"],
                            e["overtime_hours"], e["basic_salary"], e["payroll_status"],
                            e["report_status"], e["system_status"]))

def employee(employee_id):
    with closing(sqlite3.connect(DB)) as db:
        db.row_factory = sqlite3.Row
        row = db.execute("""SELECT e.*, m.period, m.present_days, m.leave_days,
            m.overtime_hours, m.basic_salary, m.payroll_status, m.report_status, m.system_status
            FROM employees e JOIN monthly_records m ON m.employee_id=e.id
            WHERE e.id=? ORDER BY m.period DESC LIMIT 1""", (employee_id,)).fetchone()
        return dict(row) if row else None

def attendance_leave(e):
    return {"present_days": e["present_days"], "leave_days": e["leave_days"]}

def overtime(e):
    return {"hours": e["overtime_hours"]}

def payroll(e):
    return {"basic_salary": e["basic_salary"], "status": e["payroll_status"]}

def reports(e):
    return {"status": e["report_status"]}

def technical(e):
    return {"status": e["system_status"]}

def record_request(employee_id, kind):
    with closing(sqlite3.connect(DB)) as db, db:
        db.execute("INSERT INTO requests (employee_id, kind) VALUES (?,?)", (employee_id, kind))

def update_demo_salary(employee_id):
    # Set the same demo target on every confirmation.
    targets = {"101": 32000, "102": 30000, "103": 37000, "104": 34000}
    target = targets[employee_id]
    with closing(sqlite3.connect(DB)) as db, db:
        db.execute("""UPDATE monthly_records SET basic_salary=?
            WHERE employee_id=? AND period=(SELECT MAX(period) FROM monthly_records WHERE employee_id=?)""",
            (target, employee_id, employee_id))
        db.execute("INSERT INTO requests (employee_id, kind) VALUES (?,?)", (employee_id, "demo_salary_update"))
    return target

def verify_code(caller, code):
    employee_id = IDENTITIES.get(caller)
    if not employee_id or not isinstance(code, str) or len(code) != 4 or not code.isascii() or not code.isdigit():
        return False
    digest = hashlib.pbkdf2_hmac("sha256", code.encode(), ("ivr-demo-" + employee_id).encode(), 120000).hex()
    return hmac.compare_digest(digest, ACCESS_HASHES.get(employee_id, ""))

def step(state, digit, caller):
    employee_id = IDENTITIES.get(caller)
    if not employee_id:
        return {"state": "end", "prompt": "आपली प्रात्यक्षिक ओळख उपलब्ध नाही."}
    if state == "locked":
        return {"state": "end", "prompt": "चुकीच्या प्रयत्नांमुळे प्रात्यक्षिक कॉल समाप्त होत आहे."}
    verified = "verified:" + employee_id
    if state not in (verified, verified + ":confirm"):
        prefix = "प्रवेश कोड चुकीचा आहे. " if state == "pin_error" else ""
        return {"state": "pin", "prompt": prefix + PIN_PROMPT}
    inner_state = "hr_confirm:" + employee_id if state.endswith(":confirm") else "main"
    result = menu_step(inner_state, digit, caller)
    result["state"] = verified + (":confirm" if result["state"].startswith("hr_confirm:") else "")
    return result

def menu_step(state, digit, caller):
    employee_id = IDENTITIES.get(caller)
    if employee_id is None:
        return {"state": "unknown", "prompt": "आपली प्रात्यक्षिक ओळख उपलब्ध नाही. कृपया नोंदणीकृत प्रात्यक्षिक ओळख वापरा."}
    pending = state == "hr_confirm:" + employee_id
    if pending:
        if digit == "1":
            target = update_demo_salary(employee_id)
            return {"state": "main", "tool": "update_demo_salary", "data": {"basic_salary": target},
                    "prompt": f"प्रात्यक्षिक बेसिक सॅलरी {target} रुपये अशी अद्ययावत केली आहे."}
        return {"state": "main", "prompt": "बदल रद्द केला आहे. " + MAIN}
    if digit is None or digit == "9":
        return {"state": "main", "prompt": MAIN}
    e = employee(employee_id)
    if not e:
        return {"state": "main", "prompt": "प्रात्यक्षिक माहिती उपलब्ध नाही."}
    if digit == "1":
        data = attendance_leave(e)
        name = "attendance_leave"
        reply = f"या महिन्यात आपली उपस्थिती {data['present_days']} दिवस आहे. रजेची शिल्लक {data['leave_days']} दिवस आहे."
    elif digit == "2":
        data, name = overtime(e), "overtime"
        reply = f"या महिन्यात नोंदवलेला ओव्हरटाईम {data['hours']} तास आहे."
    elif digit == "3":
        data, name = payroll(e), "payroll"
        status = "अदा केला आहे" if data["status"] == "paid" else "प्रक्रियेत आहे"
        reply = f"आपला बेसिक पगार {data['basic_salary']} रुपये आहे. पगार {status}."
    elif digit == "4":
        data, name = reports(e), "reports"
        reply = "आपला प्रात्यक्षिक रिपोर्ट तयार आहे." if data["status"] == "ready" else "आपला प्रात्यक्षिक रिपोर्ट तयार होत आहे."
    elif digit == "5":
        target = {"101": 32000, "102": 30000, "103": 37000, "104": 34000}[employee_id]
        return {"state": "hr_confirm:" + employee_id, "tool": "employee",
                "data": {"name": e["name"], "basic_salary": e["basic_salary"]},
                "prompt": f"प्रात्यक्षिक कर्मचारी {e['name']}. सध्याचा बेसिक पगार {e['basic_salary']} रुपये आहे. तो {target} रुपये करण्यासाठी एक दाबा. रद्द करण्यासाठी दोन दाबा."}
    elif digit == "6":
        data, name = technical(e), "technical"
        reply = "प्रणाली सुरू आहे." if data["status"] == "ok" else "प्रणालीची तांत्रिक तपासणी सुरू आहे."
    elif digit == "0":
        record_request(employee_id, "support_callback")
        return {"state": "main", "tool": "support_callback", "data": {"recorded": True},
                "prompt": "प्रात्यक्षिक प्रतिनिधी संपर्क विनंती नोंदवली आहे. मुख्य मेनूसाठी नऊ दाबा."}
    else:
        return {"state": "main", "prompt": "कृपया वैध पर्याय निवडा. " + MAIN}
    return {"state": "main", "tool": name, "data": data,
            "prompt": reply + " मुख्य मेनूसाठी नऊ दाबा."}
