"""Standalone smoke-test policy. Does not import the simulator or read game data."""
import json
import random
import sys

rng = random.Random(int(sys.argv[1]) if len(sys.argv)>1 else None)
threshold = rng.choice([1,2])
for line in sys.stdin:
    v = json.loads(line)
    note = ""
    if v["phase"] == "radio":
        action = "tara" if not v["heard"] or v["hint"] else "başla"
    else:
        choices = v["choices"]
        tests = [o for o in choices if o.get("test")]
        if tests:
            action = rng.choice(tests)["id"]
        elif any("Serbest" in o["text"] for o in choices):
            if len(choices)>2:
                action = choices[-1]["id"]
            else:
                signs = 0
                for t in v["tests"]:
                    result = t["result"].lower()
                    if "titreme" in result or "kızar" in result or (
                            t["test"]=="PulseTest" and int(result.split()[0])>100):
                        signs += 1
                quarantine = signs>=threshold
                note = f"Deneme botu, {signs} işaret, eşik {threshold}"
                action = next(o["id"] for o in choices if ("Serbest" in o["text"]) != quarantine)
        else:
            action = rng.choice(choices)["id"]
    print(json.dumps({"action":action,"note":note}),flush=True)
