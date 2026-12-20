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
            s.act(decide(v,0 if s.phase=="radio" or s.ch["isDiseased"] else 1))
        self.assertEqual(len(s.records),24)
        self.assertEqual(s.score()["diseasedLetIn"],12)
        self.assertEqual(len(s.broadcasts),8)
        self.assertEqual(s.score()["totalTestsRun"],65)
        self.assertTrue(s.good())
        for n in (6,7):
            s.records=[dict(isDiseased=True,correct=True,decision="quarantined",tests=[])]*n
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
                # The two relatives arrive after an earlier case, with or without a disclosure.
                if s.key in ("sophia", "maya"):
                    stack=[]
                    for prior in ("released","quarantined"):
                        for heard in (False,True):
                            state=copy.copy(s)
                            state.decisions={"walter" if s.key=="sophia" else "owen":prior}
                            state.flags={"walter_family_explained"} if heard else set()
                            stack.append(state)
                seen=set()
                covered=set()
                while stack:
                    state=stack.pop()
                    if state.records:
                        continue
                    ident=(state.node,tuple(state.decisions.items()),frozenset(state.flags),tuple(sorted(state.done)),state.budget(),
                           sum(1 for a in state.picks if a["nodeId"] in state.case["menus"]))
                    if ident in seen:
                        continue
                    seen.add(ident)
                    choices=state.choices()
                    self.assertTrue(choices)
                    for j,(idx,opt) in enumerate(choices):
                        covered.add((state.node,idx))
                        clone=copy.copy(state)
                        for name in ("counts","done","flags","picks","dialogue","tests","decisions","records","rng"):
                            setattr(clone,name,copy.copy(getattr(state,name)))
                        clone.act(j+1)
                        stack.append(clone)
                disabled={s.g.get(test)["dialogueEventKey"] for test in day.get("disabledTests",[])}
                expected={(k,i) for k,n in s.case["nodes"].items()
                          for i,opt in enumerate(n.get("choices",[])) if opt["eventKey"] not in disabled}
                self.assertEqual(covered,expected,s.name())

    def at_case(self,key):
        s=Session(self.g,42,False)
        for day in self.g.days:
            for i,ref in enumerate(day["characters"]):
                if self.g.key(self.g.get(ref))!=key:
                    continue
                s.day=day
                s.day_index=day["dayNumber"]-1
                s.index=i-1
                s.next_case()
                return s
        self.fail(key)

    def pick(self,s,event):
        s.act(next(i for i,(_,opt) in enumerate(s.choices(),1) if opt["eventKey"]==event))

    def menu(self,s):
        while s.node not in s.case["menus"]:
            s.act(2 if s.choices()[0][1]["eventKey"]=="arrest_character" else 1)

    def skip(self,s):
        s.act(next(i for i,(_,o) in enumerate(s.choices(),1) if "Without Testing" in o["text"]))

    def test_limit_and_radio(self):
        for policy,expected,last,good in (("all",14,"Clara Sterling",True),
                                           ("healthy_first",20,"Julian Mercer",False),
                                           ("free",24,"Iris Hayes",False)):
            s=Session(self.g,7,False)
            while s.phase!="end":
                if s.phase=="radio":
                    for _ in s.channels:
                        s.act("tara")
                    s.act("başla")
                    continue
                self.menu(s)
                self.skip(s)
                admit=policy=="all" or (policy=="healthy_first" and
                      (not s.ch["isDiseased"] or s.key in ("sophia","chengo","ava","thomas","julian")))
                self.pick(s,"quarantine_character" if admit else "release_character")
            self.assertEqual((len(s.records),s.records[-1]["name"],s.good()),(expected,last,good))
            self.assertEqual(s.beds_left(),14 if policy=="free" else 0)
            self.assertEqual(s.day["dayNumber"],5)
            self.assertEqual(s.broadcasts[-1]["station"],"Devlet" if good else "Korsan")

    def test_skip_and_disabled(self):
        for key in self.g.cases:
            s=self.at_case(key)
            self.menu(s)
            limit=2 if s.day["dayNumber"]==3 else 3
            self.skip(s)
            self.assertEqual(s.budget(),limit)
            s.act(3)
            self.assertEqual(s.budget(),limit)
            self.assertEqual(any(o["eventKey"]=="pulse_test" for _,o in s.choices()),s.day["dayNumber"]!=2)
            for i in range(limit):
                self.assertEqual(s.budget(),limit-i)
                s.act(1)
                if i+1<limit:
                    s.act(3)
            self.assertEqual(len(s.tests),limit)
            self.assertEqual(len(s.choices()),2)
            if key=="ava":
                self.assertEqual(s.view()["file"]["recentMedication"],"Psikiyatrik ilaç")

    def test_arrest_and_combined_broadcast(self):
        s=self.at_case("benjamin")
        s.decisions.update(davis="released",elisha="released")
        s.act(2)
        s.act(1)
        self.pick(s,"arrest_character")
        self.assertEqual((s.decisions["benjamin"],s.beds_left()),("arrested",14))
        self.assertEqual((s.score()["arrested"],s.score()["healthyQuarantined"]),(1,0))
        s.new_day()
        text=" ".join(next(ch["lines"] for ch in s.channels.values() if ch["station"]=="Korsan"))
        self.assertIn("tutuklandı",text)
        self.assertIn("parti verdi",text)
        self.assertNotIn("tüm dünyayı",text)
        for n in (6,7):
            for decision in ("released","quarantined"):
                s.day_index=3
                s.decisions["davis"]=decision
                s.records=[dict(isDiseased=True,correct=True,decision="quarantined",tests=[])]*n
                s.new_day()
                ch=next(iter(s.channels.values()))
                self.assertEqual(ch["station"],"Devlet" if n==7 else "Korsan")
                self.assertEqual(any("pilot" in line or "Davis" in line for line in ch["lines"]),decision=="released")

    def test_relatives_and_disclosures(self):
        for heard in (True,False):
            w=self.at_case("walter")
            w.act(1)
            w.act(2 if heard else 1)
            self.menu(w)
            self.assertEqual("walter_family_explained" in w.flags,heard)
            for prior in ("quarantined","released"):
                s=self.at_case("sophia")
                s.decisions["walter"]=prior
                s.flags=w.flags
                s.act(1)
                self.assertEqual(len(s.choices()),2)
                self.assertIn("gözlem" if prior=="quarantined" else "Gitmesine",s.view()["choices"][0]["text"])
                s.act(1)
                self.assertEqual(len(s.choices()),1+heard)
                s.act(1)
                self.assertEqual(len(s.choices()),1+heard)
        for prior in ("quarantined","released"):
            for final in ("quarantined","released"):
                s=self.at_case("maya")
                s.decisions["owen"]=prior
                self.menu(s)
                self.skip(s)
                self.pick(s,"release_character" if final=="released" else "quarantine_character")
                reply=s.records[0]["dialogue"][-1]["kişi"]
                self.assertIn({("released","released"):"yanına",("released","quarantined"):"tek başına",
                               ("quarantined","released"):"iyileştirin",("quarantined","quarantined"):"birlikte"}[prior,final],reply)
                s.new_day()
                pirate=next(ch["lines"] for ch in s.channels.values() if ch["station"]=="Korsan")
                self.assertEqual(any("Anlat Owen" in l for l in pirate),prior=="released" and final=="quarantined")
                self.assertEqual(any("sızdırılan" in l for l in pirate),prior==final=="quarantined")
        for first in (1,2):
            s=self.at_case("julian")
            s.act(first)
            self.assertEqual(len(s.choices()),2 if first==1 else 1)
            s=self.at_case("hana")
            s.act(first)
            self.menu(s)
            self.pick(s,"blood_test")
            self.assertEqual("anlattığım" in s.dialogue[-1]["kişi"],first==2)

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
                    self.assertEqual(values,[7,0,7])
                    self.assertEqual(len(batch.results),3)
                    for i,r in batch.results.items():
                        early=r["summary"]["decisionsMade"]==14
                        self.assertEqual(len(r["radio"]),6 if early else 8)
                        self.assertEqual(r["radio"][-1]["day"],5)
                        self.assertEqual(early,r["summary"]["diseasedLetIn"]==7)
                        self.assertTrue(all(p["note"]==f"agent{i}" for x in r["characters"] for p in x["choices"]))
                        freq=[b["mhz"] for b in r["radio"] if b["station"]=="Korsan"]
                        self.assertTrue(all(round(abs(a-b),1)>=2 for a,b in zip(freq,freq[1:])))
                finally:
                    server.shutdown()
                    thread.join()


if __name__=="__main__":
    unittest.main()
