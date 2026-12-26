# Unity helper.
#   uw.py compile [timeout]                      refresh and wait for script compilation
#   uw.py menu "<menu path>" <result file> [timeout]   run a check menu and wait for its result file
import subprocess, sys, time, os, json

B = [sys.executable, "-E", "-X", "utf8", "outputs/laboratory-cleanup-2026-10-30/unity_bridge.py"]
NL = chr(10)


def call(cmd, arg=None):
    try:
        r = subprocess.run(B + [cmd] + ([json.dumps(arg, ensure_ascii=False)] if arg is not None else []),
                           capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=20)
        return r.stdout + r.stderr
    except Exception as e:
        return "BRIDGE " + str(e)


def errors():
    out = call("read_console", {"action": "get", "types": ["error"], "count": 400, "format": "plain"})
    try:
        data = json.loads(out)["result"]["data"]
    except Exception:
        data = out.splitlines()
    return sorted(set(str(l) for l in data if "error CS" in str(l)))


DLLS = ["Library/ScriptAssemblies/Assembly-CSharp.dll", "Library/ScriptAssemblies/Assembly-CSharp-Editor.dll"]


def stamp():
    return [os.path.getmtime(p) if os.path.exists(p) else 0 for p in DLLS]


def console_wait(menu, needle, timeout):
    """Run a menu whose check reports through the console; wait for `needle` or a check failure."""
    print(call("execute_menu_item", {"menu_path": menu})[:200])
    end = time.time() + timeout
    while time.time() < end:
        time.sleep(6)
        out = call("read_console", {"action": "get", "types": ["error", "log"], "count": 5000, "format": "plain"})
        try:
            data = [str(x) for x in json.loads(out)["result"]["data"]]
        except Exception:
            continue
        hit = [l for l in data if needle in l]
        if hit:
            print(hit[-1][:600]); return 0
        bad = [l for l in data if "InvalidOperationException" in l or "FAIL" in l or "Exception:" in l]
        if bad:
            print("FAILED" + NL + NL.join(x[:700] for x in bad[-4:])); return 1
    print("TIMEOUT waiting for " + needle); return 2



if sys.argv[1] == "compile":
    # Compile errors stay in the console until the next compile, so success is judged by the Editor DLL being rebuilt.
    before = stamp()
    # Unity may have compiled on its own already: Editor DLL newer than every changed script.
    changed = [l[3:].strip().strip('"') for l in subprocess.run(["git", "status", "--porcelain"], capture_output=True, text=True, encoding="utf-8").stdout.splitlines() if l.strip().endswith('.cs') or l.strip().endswith('.cs"')]
    # A runtime-only change with an unchanged public surface rebuilds only Assembly-CSharp.dll.
    fresh = all(before[1 if "/Editor/" in p else 0] > os.path.getmtime(p) for p in changed if os.path.exists(p))
    if changed and fresh and "pong" in call("ping"):
        e = errors()
        print("ALREADY COMPILED" if not e else "COMPILED BUT ERRORS" + NL + NL.join(e[:40]))
        sys.exit(1 if e else 0)
    call("execute_menu_item", {"menu_path": "Assets/Refresh"})
    limit = int(sys.argv[2]) if len(sys.argv) > 2 else 120
    start = time.time()
    while time.time() - start < limit:
        time.sleep(3)
        now = stamp()
        if now != before:
            time.sleep(4)
            if "pong" in call("ping") and stamp() == now:
                e = errors()
                print("COMPILED" if not e else "COMPILED BUT ERRORS" + NL + NL.join(e[:40]))
                sys.exit(1 if e else 0)
        elif time.time() - start > 45:
            e = errors()
            if e:
                print("COMPILE ERRORS" + NL + NL.join(e[:40]))
                sys.exit(1)
    print("TIMEOUT: Editor assembly not rebuilt and no errors")
    sys.exit(2)
elif sys.argv[1] == "console":
    sys.exit(console_wait(sys.argv[2], sys.argv[3], int(sys.argv[4]) if len(sys.argv) > 4 else 600))
else:
    menu, result = sys.argv[2], sys.argv[3]
    timeout = int(sys.argv[4]) if len(sys.argv) > 4 else 300
    if os.path.exists(result):
        os.remove(result)
    print(call("execute_menu_item", {"menu_path": menu})[:300])
    end = time.time() + timeout
    while time.time() < end:
        time.sleep(2)
        if os.path.exists(result):
            time.sleep(1)
            print(open(result, encoding="utf-8", errors="replace").read()[:4000])
            sys.exit(0)
    print("TIMEOUT waiting for " + result)
    sys.exit(2)
