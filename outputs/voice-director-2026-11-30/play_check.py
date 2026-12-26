# Play'e girer, konsola sonuç yazan bir doğrulama menüsünü çalıştırır, beklenen satırı bekler, Play'den çıkar.
# Kullanım: play_check.py "<menü yolu>" "<beklenen metin>" [saniye]
import json, subprocess, sys, time

B = [sys.executable, "-E", "-X", "utf8", "outputs/laboratory-cleanup-2026-10-30/unity_bridge.py"]


def call(cmd, arg=None):
    try:
        r = subprocess.run(B + [cmd] + ([json.dumps(arg, ensure_ascii=False)] if arg is not None else []),
                           capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=25)
        return r.stdout + r.stderr
    except Exception as e:
        return "BRIDGE " + str(e)


menu, needle = sys.argv[1], sys.argv[2]
limit = int(sys.argv[3]) if len(sys.argv) > 3 else 600
call("manage_editor", {"action": "stop"})
time.sleep(6)
call("read_console", {"action": "clear"})
call("manage_editor", {"action": "play"})
for _ in range(25):
    time.sleep(3)
    if "pong" in call("ping"):
        break
time.sleep(5)
print(call("execute_menu_item", {"menu_path": menu})[:160])
end, code, seen_play = time.time() + limit, 2, True
while time.time() < end:
    time.sleep(8)
    out = call("read_console", {"action": "get", "types": ["error", "log"], "count": 6000, "format": "plain"})
    try:
        data = [str(x) for x in json.loads(out)["result"]["data"]]
    except Exception:
        continue
    hit = [l for l in data if needle in l]
    if hit:
        print("PASS LINE:", hit[-1][:500]); code = 0; break
    bad = [l for l in data if "InvalidOperationException" in l or "Exception:" in l]
    if bad:
        print("FAILED"); print(chr(10).join(x[:600] for x in bad[-4:])); code = 1; break
if code == 2:
    print("TIMEOUT after", limit, "s waiting for", needle)
    out = call("read_console", {"action": "get", "types": ["error", "log"], "count": 6000, "format": "plain"})
    try:
        data = [str(x) for x in json.loads(out)["result"]["data"]]
        print("console lines:", len(data)); print(chr(10).join(x[:300] for x in data[-6:]))
    except Exception:
        print(out[:300])
print(call("manage_editor", {"action": "stop"})[:120])
sys.exit(code)
