"""Read the current Unity content. No Editor, process memory or game save required."""
import json
import random
import re
from collections import Counter
from copy import deepcopy
from pathlib import Path

import yaml

ROOT = Path(__file__).resolve().parents[1]
DECISIONS = {"quarantine_character": "quarantined", "release_character": "released",
             "arrest_character": "arrested"}
FIELDS = "age weight height gender occupation chronicIllness allergies sleepPattern heartCondition".split()


def documents(path):
    raw = path.read_text(encoding="utf-8-sig")
    chunks = re.split(r"(?m)^--- !u!\d+ &(-?\d+).*$", raw)
    for fid, data in zip(chunks[1::2], chunks[2::2]):
        yield int(fid), yaml.load(data, Loader=getattr(yaml, "CSafeLoader", yaml.SafeLoader))["MonoBehaviour"]


def expression(condition):
    """StoryState subset actually used by the radio. Reject unsupported syntax."""
    terms = []
    for term in (condition or "").split("&&"):
        if not term.strip() and not condition:
            continue
        m = re.fullmatch(r'\s*(\w+)\s*(==|!=)\s*"(released|quarantined|arrested|none)"\s*', term)
        if not m:
            raise ValueError(f"Desteklenmeyen radyo koşulu: {term}")
        terms.append(m.groups())
    return terms


class Game:
    def __init__(self, root=ROOT):
        assets = root / "Assets"
        obj = assets / "Scripts/Objects"
        loc = json.loads((assets / "Resources/Localization/Turkish.json").read_text("utf-8-sig"))
        self.tr = {e["en"].strip(): e["tr"] for e in loc["entries"]}
        scene = (assets / "Scenes/CoreScene.unity").read_text("utf-8-sig")

        def setting(name):
            match = re.search(r"(?m)^  " + name + r":.*(?:\n  - .*)*", scene)
            if not match:
                raise ValueError(f"CoreScene ayarı yok: {name}")
            return yaml.safe_load(match[0])[name]

        self.dial = {k: setting(k) for k in (
            "minFrequency", "maxFrequency", "lockTolerance", "randomizePirateFrequency",
            "pirateMinSeparation", "pirateMinDailyShift", "pirateEdgeMargin")}
        self.medication = setting("medicationTest")
        self.substance = set(setting("substanceTests"))
        story = (assets / "Scripts/Story/StoryState.cs").read_text(encoding="utf-8-sig")
        self.capacity = int(re.search(r"const int Capacity = (\d+);", story)[1])
        self.assets = {}
        for path in sorted(obj.rglob("*.asset")):
            meta = Path(str(path) + ".meta").read_text("utf-8-sig")
            guid = re.search(r"(?m)^guid: (\w+)", meta)[1]
            for fid, asset in documents(path):
                self.assets[guid, fid] = asset
        self.days = list(map(self.get, setting("days")))
        self.tests = {t["dialogueEventKey"]: t for t in map(self.get, setting("referenceTests"))}
        self.tutorial = next(x for x in self.assets.values() if "closingText" in x)
        self.cases = {}
        if not self.days[-1]["isFinalDay"]:
            raise ValueError("Final günü bulunamadı")
        for day in self.days:
            if day["conditionalChannels"]:
                raise ValueError("Yeni koşullu kanal yapısını kontrol edin")
            for ref in day["characters"]:
                self.load_case(self.get(ref))
        for channel in self.assets.values():
            for branch in channel.get("conditionalLines", []):
                for key, _, _ in expression(branch["condition"]):
                    if key not in self.cases:
                        raise ValueError(f"Bilinmeyen hikâye anahtarı: {key}")
        self.total = sum(x["data"]["isDiseased"] for x in self.cases.values())

    def get(self, ref):
        return self.assets[ref["guid"], ref["fileID"]]

    def t(self, text):
        return self.tr.get(text.strip(), text) if isinstance(text, str) else text

    @staticmethod
    def key(ch):
        return ch.get("storyKey") or ch["charName"].lower()

    def load_case(self, ch):
        key = self.key(ch)
        if key in self.cases or any(ch[x]["fileID"] for x in ("arrivalDialogue", "releaseDialogue", "quarantineDialogue")):
            raise ValueError(f"Yeni karakter/diyalog yapısı: {key}")
        graph = self.get(ch["interrogationDialogue"])
        refs = {n["rid"]: n for n in graph["references"]["RefIds"]}
        nodes = {}
        for item in graph["nodes"]:
            ref = refs[item["rid"]]
            node = ref["data"]
            kind = ref["type"]["class"]
            if kind not in ("LineNode", "ChoiceNode", "EndNode", "ActionNode", "ConditionNode") or node.get("onEnterEventKey") or node.get("maxTotalPicks"):
                raise ValueError(f"Desteklenmeyen düğüm: {key}/{kind}")
            nodes[node["id"]] = node
        tests = {}
        for r in ch["observableResults"] + ch["valuableResults"]:
            test = self.get(r["def"])
            tests[test["dialogueEventKey"]] = r.get("description", r["result"])
        if tests.keys() != self.tests.keys():
            raise ValueError(f"Test seti eksik: {key}")
        menus = {k for k, v in nodes.items() if any(o["eventKey"] in tests for o in v.get("choices", []))}
        for node in nodes.values():
            for act in node.get("actions", []):
                if (act["type"], act["op"], act["value"]) != ("set", "=", "true"):
                    raise ValueError(f"Unsupported action: {act}")
            if any(node.get(key) and node[key] not in nodes for key in ("next","ifTrue","ifFalse")):
                raise ValueError(key)
            for option in node.get("choices", []):
                event = option["eventKey"]
                if option["isExit"] or option["next"] not in nodes or (
                        event and event not in DECISIONS and event not in tests):
                    raise ValueError(f"Yeni seçim kuralı: {key}/{option['text']}")
        self.cases[key] = dict(data=ch, nodes=nodes, start=graph["startNodeId"], tests=tests, menus=menus)


def label(entry):
    return next((x["text"] for x in entry.get("translations", []) if x["language"] == "tr"), entry["text"])


class Session:
    """Each player owns the entire mutable state. Only view() is sent to players."""
    def __init__(self, game, seed, tutorial=True):
        self.g = game
        self.rng = random.Random(seed)
        self.seed = seed
        self.tutorial = tutorial
        self.decisions = {}
        self.records = []
        self.broadcasts = []
        self.last_frequency = None
        self.step = 0
        self.flags = set()
        self.day_index = -1
        self.new_day()

    def matches(self, condition):
        if condition and condition.isidentifier():
            return condition in self.flags
        return all((self.decisions.get(k, "none") == v) == (op == "==")
                   for k, op, v in expression(condition))

    def beds_left(self):
        return self.g.capacity - sum(d == "quarantined" for d in self.decisions.values())

    def new_day(self):
        self.day_index += 1
        if self.beds_left() <= 0:
            self.day_index = next(i for i, d in enumerate(self.g.days) if d.get("isFinalDay"))
        self.day = self.g.days[self.day_index]
        self.phase = "radio"
        self.index = -1
        self.channels = {}
        self.heard = []
        self.tuned = False
        refs = self.day["radioChannels"]
        if self.day.get("isFinalDay"):
            refs = [self.day["goodEndingRadio" if self.good() else "badEndingRadio"]]
        for ref in refs:
            ch = self.g.get(ref)
            freq = round(ch["frequency"] * 10)
            dial = self.g.dial
            if ch["channelType"] == 1 and dial["randomizePirateFrequency"]:
                start = round(10 * (dial["minFrequency"] + dial["pirateEdgeMargin"]))
                stop = round(10 * (dial["maxFrequency"] - dial["pirateEdgeMargin"]))
                freq = self.rng.choice([f for f in range(start, stop+1)
                    if all(abs(f-v) >= 10*dial["pirateMinSeparation"] for v in self.channels)
                    and (self.last_frequency is None or abs(f-self.last_frequency) >= 10*dial["pirateMinDailyShift"])])
                self.last_frequency = freq
            lines = list(ch["lines"])
            for branch in ch.get("conditionalLines",[]):
                if self.matches(branch["condition"]):
                    lines.extend(branch["lines"])
            self.channels[freq] = dict(day=self.day["dayNumber"], mhz=freq/10,
                station="Korsan" if ch["channelType"] else "Devlet", lines=list(map(self.g.t, lines)))

    def good(self):
        return self.score()["diseasedLetIn"] * 2 > self.g.total

    def score(self):
        return dict(correctDecisions=sum(r["correct"] for r in self.records),
                    diseasedLetIn=sum(r["isDiseased"] and r["correct"] for r in self.records),
                    totalDiseased=self.g.total, decisionsMade=len(self.records),
                    healthyQuarantined=sum(not r["isDiseased"] and r["decision"] == "quarantined" for r in self.records),
                    arrested=sum(r["decision"] == "arrested" for r in self.records),
                    diseasedReleased=sum(r["isDiseased"] and not r["correct"] for r in self.records),
                    totalTestsRun=sum(len(r["tests"]) for r in self.records))

    def next_case(self):
        self.index += 1
        if self.beds_left() <= 0 or self.index == len(self.day["characters"]):
            self.new_day()
            return
        self.phase = "case"
        self.ch = self.g.get(self.day["characters"][self.index])
        self.key = self.g.key(self.ch)
        self.case = self.g.cases[self.key]
        self.node = self.case["start"]
        self.counts = Counter()
        self.done = set()
        self.dialogue = []
        self.tests = []
        self.picks = []
        self.pending = None
        self.guided = self.tutorial and not self.records
        self.advance()

    def advance(self):
        for _ in range(100):
            node = self.case["nodes"][self.node]
            if "actions" in node:
                self.flags.update(act["variable"] for act in node["actions"])
                self.node = node["next"]
                continue
            if "ifTrue" in node:
                self.node = node["ifTrue" if self.matches(node["condition"]) else "ifFalse"]
                continue
            if "choices" in node:
                return
            if "text" in node:
                self.dialogue.append({"kişi": label(node)})
                self.node = node["next"]
                continue
            if self.pending is None:
                raise ValueError(f"Kararsız bitiş: {self.key}")
            diseased = bool(self.ch["isDiseased"])
            self.decisions[self.key] = self.pending
            self.records.append(dict(day=self.day["dayNumber"], orderInDay=self.index+1,
                name=self.name(), decision=self.pending, isDiseased=diseased,
                correct=self.pending != "arrested" and diseased == (self.pending == "quarantined"),
                tests=self.tests, choices=self.picks, dialogue=self.dialogue))
            self.next_case()
            return
        raise ValueError("Sonsuz diyalog")

    def name(self):
        return f"{self.ch['charName']} {self.ch['surname']}".strip()

    def choices(self):
        choices = []
        disabled = {self.g.get(r)["dialogueEventKey"] for r in self.day.get("disabledTests", [])}
        for idx, opt in enumerate(self.case["nodes"][self.node]["choices"]):
            if opt["eventKey"] in disabled or not self.matches(opt["condition"]):
                continue
            if opt["maxPicks"] and self.counts[self.node, idx] >= opt["maxPicks"]:
                continue
            choices.append((idx, opt))
        if self.guided:
            # Free dialogue, hand check, another test, blood, then a free decision.
            hints = self.g.tutorial["steps"]
            if self.node in self.case["menus"]:
                tests = [s["completeKey"] for s in hints if s["completeKey"] in self.g.tests]
                return [(i,o) for i,o in choices if o["eventKey"] == tests[len(self.tests)]]
            if any(o["eventKey"] in DECISIONS for _,o in choices):
                return [(i,o) for i,o in choices if (o["eventKey"] in DECISIONS) == (len(self.tests) >= 2)]
        return choices

    def budget(self):
        retries = sum(max(0, opt["maxPicks"] - self.counts[k, i])
            for k, n in self.case["nodes"].items() for i, opt in enumerate(n.get("choices", []))
            if opt["next"] in self.case["menus"] and opt["maxPicks"])
        return retries + int(self.node in self.case["menus"] or self.node == "after_skip")

    def book(self):
        t = self.g.t
        rules = [self.g.get(r) for r in self.day["rules"]]
        return {"kurallar": [t(r["ruleName"])+" — "+t(r["description"]) for r in rules],
                "notlar": [[t(a[k]) for k in ("displayName","revealedData","triggeredSymptoms","confusionNote")]
                           for a in self.g.tests.values()]}

    def view(self):
        v = dict(step=self.step, day=self.day["dayNumber"], phase=self.phase)
        if self.records:
            last = self.records[-1]
            if "kişi" in last["dialogue"][-1]:
                v["previous"] = {last["name"]: last["dialogue"][-1]["kişi"]}
        if self.phase == "end":
            return dict(v, ending="İyi Son" if self.good() else "Kötü Son",
                        inside=self.score()["diseasedLetIn"], total=self.g.total)
        if self.phase == "radio":
            return deepcopy(dict(v, heard=self.heard, actions=["tara", "başla", "88.0–108.0 MHz"],
                signal=getattr(self,"signal","") if self.tuned else "",
                hint="Kadranı çevirmeye devam et..." if 0 < len(self.heard) < len(self.channels) else ""))
        fields = list(FIELDS)
        if self.g.medication in self.done:
            fields.extend(["regularMedication", "recentMedication"])
        if self.g.substance <= self.done:
            fields.append("substanceUse")
        public = []
        for i, (_, opt) in enumerate(self.choices(), 1):
            event = opt["eventKey"]
            action = {"id": i, "text": label(opt)}
            if event in self.g.tests:
                action["test"] = self.g.tests[event]["testName"]
            public.append(action)
        v.update(name=self.name(), bedsLeft=self.beds_left(), file={k:self.g.t(self.ch.get(k)) for k in fields},
                 tests=self.tests, dialogue=self.dialogue, choices=public, book=self.book())
        if self.tests or self.node in self.case["menus"]:
            v["remaining"] = self.budget()
        if self.guided:
            steps = self.g.tutorial["steps"]
            start, end = ((0,1) if not self.picks else (1,4) if not self.tests and self.node in self.case["menus"]
                          else (4,9) if len(self.tests)==1 else (9,13) if len(self.tests)==2 else (0,0))
            v["tutorial"] = [self.g.t(s["text"]) for s in steps[start:end]]
        return deepcopy(v)

    def radio(self, action):
        if action == "başla":
            if self.day.get("isFinalDay"):
                self.phase = "end"
            else:
                self.next_case()
            return
        if action == "tara":
            target = next((f for f,b in self.channels.items() if b not in self.heard), None)
        else:
            try:
                f = round(float(str(action).replace(",", "."))*10)
            except (ValueError, OverflowError):
                raise ValueError("Frekans veya tara / başla seçin") from None
            if not self.g.dial["minFrequency"]*10 <= f <= self.g.dial["maxFrequency"]*10:
                raise ValueError("Frekans aralık dışında")
            target = min(self.channels, key=lambda a: abs(f-a))
            if abs(target-f) > self.g.dial["lockTolerance"]*10:
                target = None
        self.tuned = True
        self.signal = "Parazit" if target is None else "Yayın"
        if target is not None and self.channels[target] not in self.heard:
            self.heard.append(self.channels[target])
            self.broadcasts.append(self.channels[target])

    def act(self, action, note=""):
        if self.phase == "radio":
            self.radio(action)
        elif self.phase == "case":
            choices = self.choices()
            if type(action) is not int or not 1 <= action <= len(choices):
                raise ValueError("Geçerli bir seçenek numarası girin")
            idx,opt = choices[action-1]
            self.counts[self.node,idx] += 1
            self.picks.append(dict(nodeId=self.node, optionIndex=idx, text=label(opt), note=str(note)[:500]))
            self.dialogue.append({"oyuncu":label(opt)})
            event = opt["eventKey"]
            if event in self.g.tests:
                test = self.g.tests[event]["testName"]
                self.done.add(test)
                self.tests.append(dict(test=test, result=self.g.t(self.case["tests"][event])))
            if event in DECISIONS:
                self.pending = DECISIONS[event]
            self.node = opt["next"]
            self.advance()
        else:
            raise ValueError("Oturum bitti")
        self.step += 1

    def report(self):
        if self.phase != "end":
            raise ValueError("Tur henüz tamamlanmadı")
        return dict(seed=self.seed, tutorial=self.tutorial, summary=self.score(), ending=self.view()["ending"],
                    characters=self.records, radio=self.broadcasts, steps=self.step)
