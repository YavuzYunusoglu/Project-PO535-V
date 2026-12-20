import json
import tempfile
import threading
import unittest
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from engine import Game, Session
from Ajan.oyna import play
from sim import Batch, Broker


def decide(v, policy):
    if v["phase"] == "radio":
        return "tara" if not v["heard"] or v["hint"] else "başla"
    options = v["choices"]
    tests = [o for o in options if o.get("test")]
    if tests:
        return tests[0]["id"]
    if any("Serbest" in o["text"] for o in options):
        if len(options)>2:
            return options[-1]["id"]
        return options[policy]["id"]
    return options[-1]["id"]


class TestGame(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.g=Game()

    def test_content(self):
        self.assertEqual((len(self.g.days),len(self.g.cases),len(self.g.tests)), (5,24,6))
        for case in self.g.cases.values():
            self.assertEqual(len(case["tests"]),6)
            seen=set()
            todo=[case["start"]]
            while todo:
                node_id=todo.pop()
                if node_id in seen:
                    continue
                seen.add(node_id)
                node=case["nodes"][node_id]
                if node.get("next"):
                    todo.append(node["next"])
                for opt in node.get("choices",[]):
                    todo.append(opt["next"])
            self.assertTrue(case["menus"] <= seen)

    def test_unlocks(self):
        s=Session(self.g,4,False)
        s.act("başla")
        while s.node not in s.case["menus"]:
            s.act(1)
        self.assertNotIn("recentMedication",s.view()["file"])
        self.assertNotIn("substanceUse",s.view()["file"])
        self.assertNotIn("isDiseased",json.dumps(s.view()))
        self.assertRaises(ValueError,s.act,0)
        s.act(1)
        self.assertIn("recentMedication",s.view()["file"])
        self.assertNotIn("substanceUse",s.view()["file"])
        s.act(3)
        self.assertNotIn("BloodTest",[a.get("test") for a in s.view()["choices"]])
        s.act(1)
        self.assertIn("substanceUse",s.view()["file"])
        s.act(3)
        s.act(1)
        self.assertEqual(len(s.view()["choices"]),2)
        self.assertRaises(ValueError,s.act,3)
        self.assertRaises(ValueError,s.report)

    def test_day_three_and_ending(self):
        s=Session(self.g,23)
        self.assertRaises(ValueError,s.act,"108.9")
        s.act(105.4)
        self.assertEqual(s.view()["heard"][0]["station"],"Devlet")
        while s.phase!="end":
            v=s.view()
            if s.phase=="case" and s.node in s.case["menus"] and not s.tests:
                self.assertEqual(v["remaining"],2 if v["day"]==3 else 3)
            s.act(decide(v,0))
        self.assertEqual(len(s.records),24)
        self.assertEqual(len(s.broadcasts),8)
        self.assertEqual(s.score()["totalTestsRun"],65)
        self.assertTrue(s.good())
        for n in (6,7):
            s.records=[dict(isDiseased=True,correct=True,tests=[])]*n
            self.assertEqual(s.good(),n==7)

    def test_all_branches(self):
        # Traverse every possible option at each reachable node and test budget.
        import copy
        for day in self.g.days[:-1]:
            for i,ref in enumerate(day["characters"]):
                s=Session(self.g,1,False)
                s.day=day
                s.day_index=day["dayNumber"]-1
                s.index=i-1
                s.next_case()
                stack=[s]
                seen=set()
                covered=set()
                while stack:
                    state=stack.pop()
                    if state.records:
                        continue
                    ident=(state.node,tuple(sorted(state.done)),state.budget(),
                           sum(1 for a in state.picks if a["nodeId"] in state.case["menus"]))
                    if ident in seen:
                        continue
                    seen.add(ident)
                    choices=state.choices()
                    self.assertTrue(choices)
                    for j,(idx,opt) in enumerate(choices):
                        covered.add((state.node,idx))
                        clone=copy.copy(state)
                        for name in ("counts","done","picks","dialogue","tests","decisions","records","rng"):
                            setattr(clone,name,copy.copy(getattr(state,name)))
                        clone.act(j+1)
                        stack.append(clone)
                expected={(k,i) for k,n in s.case["nodes"].items() for i,_ in enumerate(n.get("choices",[]))}
                self.assertEqual(covered,expected,s.name())

    def test_model_contract(self):
        from local_worker import choose
        from unittest.mock import patch
        s=Session(self.g,1,False)
        s.act("başla")
        with patch("local_worker.http.client.HTTPConnection") as fake:
            r=fake.return_value.getresponse.return_value
            r.status=200
            r.read.side_effect=[json.dumps({"choices":[{"message":{"content":answer}}]})
                               for answer in ['{}','{"action":900}','{"action":2}']]
            self.assertEqual(choose(s.view(),"mock",1234)["action"],2)
            self.assertEqual(fake.call_count,3)

    def test_parallel_http(self):
        with tempfile.TemporaryDirectory() as tmp:
            batch=Batch(self.g,3,82,True,Path(tmp)/"runs","test")
            with Broker(batch) as server:
                thread=threading.Thread(target=server.serve_forever,daemon=True)
                thread.start()
                codes=[f"{server.server_port}.{key}" for key in server.keys]
                def run(i):
                    v=play(codes[i],{})
                    while v["phase"]!="end":
                        self.assertNotIn("correct",json.dumps(v))
                        self.assertLess(v["step"],300)
                        v=play(codes[i],dict(step=v["step"],action=decide(v,i%2),note=f"agent{i}"))
                    return v["inside"]
                try:
                    self.assertRaises(ValueError,play,f"{server.server_port}.invalid",{})
                    play(codes[0],dict(step=0,action="tara"))
                    self.assertRaises(ValueError,play,codes[0],dict(step=0,action="başla"))
                    self.assertEqual(play(codes[1],{})["heard"],[])
                    with ThreadPoolExecutor(3) as pool:
                        values=list(pool.map(run,range(3)))
                    self.assertEqual(values,[12,0,12])
                    self.assertEqual(len(batch.results),3)
                    for i,r in batch.results.items():
                        self.assertEqual(len(r["radio"]),8)
                        self.assertTrue(all(p["note"]==f"agent{i}" for x in r["characters"] for p in x["choices"]))
                        freq=[b["mhz"] for b in r["radio"] if b["station"]=="Korsan"]
                        self.assertTrue(all(round(abs(a-b),1)>=2 for a,b in zip(freq,freq[1:])))
                finally:
                    server.shutdown()
                    thread.join()


if __name__=="__main__":
    unittest.main()
