"""Portable agent client. Requires only Python's standard library and one session code."""
import argparse
import http.client
import json
import sys

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")


def play(code, request):
    port, key = code.split(".",1)
    connection = http.client.HTTPConnection("127.0.0.1",int(port),timeout=15)
    try:
        connection.request("POST","/play",body=json.dumps(request).encode(),
                           headers={"Authorization":"Bearer "+key,"Content-Type":"application/json"})
        response = connection.getresponse()
        state = json.loads(response.read())
        if response.status != 200:
            raise ValueError(state["error"])
        return state
    finally:
        connection.close()


if __name__=="__main__":
    parser=argparse.ArgumentParser(description="Ajanın kendi turunu gösterir veya bir adım oynar.")
    parser.add_argument("code")
    parser.add_argument("step",nargs="?",type=int)
    parser.add_argument("action",nargs="?")
    parser.add_argument("note",nargs="?",default="")
    args=parser.parse_args()
    if (args.step is None) != (args.action is None):
        parser.error("Adım ve seçenek birlikte gerekli")
    body={}
    if args.step is not None:
        body={"step":args.step,"action":int(args.action) if args.action.isdecimal() else args.action,"note":args.note}
    try:
        print(json.dumps(play(args.code,body),ensure_ascii=False,indent=2))
    except (ValueError,OSError,http.client.HTTPException) as exc:
        sys.exit(f"Oturum hatası: {exc}")
