"""Optional post-run fidelity check. Never imported by the simulator."""
import json
from pathlib import Path
from engine import Game, ROOT, Session


def replay(g, path):
    raw = json.loads(path.read_text(encoding="utf-8-sig"))
    s = Session(g, 42, raw["tutorial"]["completed"])
    for day in raw["days"]:
        channels = day["radio"]["channels"]
        assert len(s.channels)==len(channels)
        for b,c in zip(s.channels.values(),channels):
            assert len(b["lines"])==c["linesTotal"], (path,day["dayNumber"],b["station"])
            s.act("tara")
        s.act("başla")
        for x in raw["characters"]:
            if x["day"] != day["dayNumber"]:
                continue
            assert s.name()==x["name"]
            for p in x["choices"]:
                assert p["nodeId"]==s.node, (x["name"],s.node,p)
                public = s.view()["choices"]
                match=[i for i,(idx,_) in enumerate(s.choices(),1) if idx==p["optionIndex"]]
                assert match, (x["name"],s.node,public,p["text"])
                s.act(match[0])
            row=s.records[-1]
            for key in ("decision","correct","isDiseased","name"):
                assert row[key]==x[key]
            assert row["tests"]==[dict(test=t["test"],result=g.t(t["result"])) for t in x["tests"]], x["name"]
    assert s.phase=="end"
    assert s.good()==(raw["summary"]["ending"]=="good")
    for key,value in s.score().items():
        assert raw["summary"][key]==value, (key,value)
    print(path.name,s.score(),s.step)


if __name__=="__main__":
    import sys
    game=Game()
    for arg in sys.argv[1:]:
        replay(game,Path(arg))
