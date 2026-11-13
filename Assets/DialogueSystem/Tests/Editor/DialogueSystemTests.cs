using System.Collections.Generic;
using System.IO;
using System.Linq;
using DialogueSystem.Editor;
using DialogueSystem.Expressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DialogueSystem.Tests
{
    public class ExpressionTests
    {
        private DialogueVariableStore store;

        [SetUp]
        public void SetUp()
        {
            store = new DialogueVariableStore();
            store.Set("status", "Government");
            store.Set("trust", 3);
            store.Set("met", true);
        }

        private DialogueValue Eval(string source) => DialogueExpression.Evaluate(source, store);

        [Test]
        public void StringEqualityIsCaseSensitive()
        {
            Assert.IsTrue(Eval("status == \"Government\"").IsTruthy);
            Assert.IsFalse(Eval("status == \"government\"").IsTruthy);
            Assert.IsTrue(Eval("status != \"government\"").IsTruthy);
        }

        [Test]
        public void LogicAndComparison()
        {
            Assert.IsTrue(Eval("trust > 2 && met").IsTruthy);
            Assert.IsFalse(Eval("trust >= 4 || !met").IsTruthy);
            Assert.IsTrue(Eval("(trust + 1) * 2 == 8").IsTruthy);
            Assert.IsTrue(Eval("not (trust < 3) and met").IsTruthy);
            Assert.IsTrue(Eval("status = 'Government'").IsTruthy, "single = is equality in conditions");
        }

        [Test]
        public void ArithmeticAndConcat()
        {
            Assert.AreEqual(5d, Eval("trust + 2").numberValue);
            Assert.AreEqual("Government!", Eval("status + \"!\"").ToString());
            Assert.AreEqual(-3d, Eval("-trust").numberValue);
        }

        [Test]
        public void UnknownVariableIsNull()
        {
            Assert.AreEqual(DialogueValueType.Null, Eval("missing").type);
            Assert.IsFalse(Eval("missing == \"x\"").IsTruthy);
        }

        [Test]
        public void ParseErrorsAreReported()
        {
            Assert.IsFalse(DialogueExpression.TryParse("status == ", out _, out var error));
            Assert.IsNotEmpty(error);
            Assert.IsFalse(DialogueExpression.TryParse("\"unclosed", out _, out _));
        }

        [Test]
        public void CollectsVariables()
        {
            CollectionAssert.AreEquivalent(new[] { "status", "trust" }, DialogueExpression.GetVariables("status == \"a\" && trust > 1"));
        }
    }

    public class JsonTests
    {
        private static string SamplePath(string file) => Path.Combine(Application.dataPath, "DialogueSystem/Samples", file);

        private readonly List<Object> created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in created.Where(o => o != null))
                Object.DestroyImmediate(obj);
            created.Clear();
        }

        private DialogueDatabase Import(string json)
        {
            var database = ScriptableObject.CreateInstance<DialogueDatabase>();
            created.Add(database);
            DialogueJsonImporter.Apply(database, DialogueJsonImporter.Parse(json));
            created.AddRange(database.dialogues);
            return database;
        }

        [TestCase("GateGuard.unity.dialogue.json")]
        [TestCase("GateGuardSimple.unity.dialogue.json")]
        public void ExportMatchesOriginal(string file)
        {
            var json = File.ReadAllText(SamplePath(file));
            var database = Import(json);
            var exported = DialogueJsonExporter.ToJObject(database, false);
            Assert.IsTrue(JToken.DeepEquals(JObject.Parse(json), exported), "Export differs:\n" + exported);
        }

        //------------- Version 2 Format ("options", "characters") -------------\\
        private const string OptionsSample = "SophiaTylor.dialogue.json";

        [Test]
        public void OptionsFormatIsParsed()
        {
            var database = Import(File.ReadAllText(SamplePath(OptionsSample)));
            Assert.AreEqual(2, database.jsonVersion);
            Assert.AreEqual("Sophia Tylor", database.FindCharacter("sophia").name);

            var graph = database.dialogues.Single();
            Assert.AreEqual(11, graph.nodes.Count);
            Assert.AreEqual("afraid", ((LineNode)graph.FindNode("n_iv6bgfi161")).emotion);
            foreach (var choice in graph.nodes.OfType<ChoiceNode>())
            {
                Assert.AreEqual(2, choice.choices.Count, choice.id);
                Assert.IsTrue(choice.choices.All(o => graph.FindNode(o.next) != null), choice.id);
            }
        }

        [Test]
        public void OptionsFormatExportIsIdentical()
        {
            var json = File.ReadAllText(SamplePath(OptionsSample)).Replace("\r\n", "\n").Trim();
            var database = Import(json);
            Assert.AreEqual(json, DialogueJsonExporter.ToJson(database, false).Trim());
        }

        [Test]
        public void OptionsFormatUnityDataRoundTrip()
        {
            var database = Import(File.ReadAllText(SamplePath(OptionsSample)));
            var graph = database.dialogues[0];
            var hub = (ChoiceNode)graph.FindNode("n_ix3lnwcqca");
            hub.maxTotalPicks = 1;
            hub.choices.Add(new ChoiceOption { text = "New", next = "n_6eiqkovws9" });

            var exported = DialogueJsonExporter.ToJObject(database, true);
            var options = (JArray)exported["dialogues"][0]["nodes"][1]["options"];
            Assert.AreEqual(3, options.Count);
            Assert.AreEqual(3, options.Select(o => (string)o["id"]).Distinct().Count());
            Assert.IsTrue(((string)options[2]["id"]).StartsWith("n_ix3lnwcqca."));

            var again = Import(exported.ToString());
            var hubAgain = (ChoiceNode)again.dialogues[0].FindNode("n_ix3lnwcqca");
            Assert.AreEqual(1, hubAgain.maxTotalPicks);
            Assert.AreEqual(3, hubAgain.choices.Count);
            Assert.AreEqual("afraid", ((LineNode)again.dialogues[0].FindNode("n_iv6bgfi161")).emotion);
        }

        [Test]
        public void OptionsFormatReimportTakesEmotionFromFile()
        {
            var json = File.ReadAllText(SamplePath(OptionsSample));
            var database = Import(json);
            var line = (LineNode)database.dialogues[0].FindNode("n_iv6bgfi161");
            line.editorPosition = new Vector2(77, 88);

            DialogueJsonImporter.Apply(database, DialogueJsonImporter.Parse(json.Replace("\"afraid\"", "\"calm\"")));
            line = (LineNode)database.dialogues[0].FindNode("n_iv6bgfi161");
            Assert.AreEqual("calm", line.emotion);
            Assert.AreEqual(new Vector2(77, 88), line.editorPosition);
        }

        [Test]
        public void CharacterNameAndColourAreUsed()
        {
            var database = Import(File.ReadAllText(SamplePath(OptionsSample)));
            var settings = ScriptableObject.CreateInstance<DialogueSettings>();
            var processor = new DialogueProcessor(new DialogueVariableStore(), settings);
            processor.Start(database.dialogues[0]);
            Assert.AreEqual("Sophia Tylor", processor.CurrentLine.speakerName);
            Assert.IsTrue(ColorUtility.TryParseHtmlString("#f5a623", out var expected));
            Assert.AreEqual(expected, processor.CurrentLine.nameColor);

            processor.Advance();
            processor.ChooseVisible(0);
            processor.Advance();
            processor.ChooseVisible(1);
            processor.Advance();
            Assert.AreEqual("passed_gate", processor.LastResult);
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void ParsesAllNodeTypes()
        {
            var database = Import(File.ReadAllText(SamplePath("GateGuard.unity.dialogue.json")));
            Assert.AreEqual(1, database.variables.Count);
            Assert.AreEqual("status", database.variables[0].name);
            Assert.AreEqual(DialogueValueType.String, database.variables[0].type);

            var graph = database.dialogues.Single();
            Assert.AreEqual("gate_guard", graph.id);
            Assert.IsInstanceOf<ActionNode>(graph.FindNode("n_70kenn31vk"));
            Assert.IsInstanceOf<ConditionNode>(graph.FindNode("n_721dq0a0xo"));
            var choice = (ChoiceNode)graph.FindNode("n_6eiqktybt5");
            Assert.AreEqual(3, choice.choices.Count);
            Assert.AreEqual(1, choice.choices[2].maxPicks);
            Assert.AreEqual("status == \"Government\"", choice.choices[2].condition);
            Assert.AreEqual("\"Government\"", ((ActionNode)graph.FindNode("n_70kenn31vk")).actions[0].value);
        }

        [Test]
        public void UnknownFieldsAndTypesAreKept()
        {
            const string json = @"{""meta"":{""v"":2},""dialogues"":[{""id"":""d"",""title"":""T"",""start"":""a"",""color"":""red"",""nodes"":[
                {""id"":""a"",""type"":""line"",""speaker"":""S"",""text"":""Hi"",""next"":""b"",""mood"":""happy""},
                {""id"":""b"",""type"":""wait"",""seconds"":2,""next"":""c""},
                {""id"":""c"",""type"":""choice"",""choices"":[{""text"":""x"",""next"":""a"",""tag"":1}]}]}]}";
            var database = Import(json);
            Assert.IsInstanceOf<UnknownNode>(database.dialogues[0].FindNode("b"));
            var exported = DialogueJsonExporter.ToJObject(database, false);
            Assert.IsTrue(JToken.DeepEquals(JObject.Parse(json), exported), "Export differs:\n" + exported);
        }

        [Test]
        public void ReimportKeepsUnityData()
        {
            var json = File.ReadAllText(SamplePath("GateGuardSimple.unity.dialogue.json"));
            var database = Import(json);
            var graph = database.dialogues[0];
            var line = (LineNode)graph.FindNode("n_6eiqkrmls4");
            var hub = (ChoiceNode)graph.FindNode("n_6eiqktybt5");
            line.emotion = "angry";
            line.editorPosition = new Vector2(123, 456);
            hub.maxTotalPicks = 2;
            hub.choices[2].isExit = true;

            // Same file, with one line text changed and one node removed.
            var changed = JObject.Parse(json);
            var nodes = (JArray)changed["dialogues"][0]["nodes"];
            nodes.OfType<JObject>().First(n => (string)n["id"] == "n_6eiqkrmls4")["text"] = "Changed";
            nodes.OfType<JObject>().First(n => (string)n["id"] == "n_6eiqkm03t7").Remove();
            DialogueJsonImporter.Apply(database, DialogueJsonImporter.Parse(changed.ToString()));

            Assert.AreSame(graph, database.dialogues[0], "the graph asset is reused");
            line = (LineNode)graph.FindNode("n_6eiqkrmls4");
            hub = (ChoiceNode)graph.FindNode("n_6eiqktybt5");
            Assert.AreEqual("Changed", line.text);
            Assert.AreEqual("angry", line.emotion);
            Assert.AreEqual(new Vector2(123, 456), line.editorPosition);
            Assert.AreEqual(2, hub.maxTotalPicks);
            Assert.IsTrue(hub.choices[2].isExit);
            Assert.IsNull(graph.FindNode("n_6eiqkm03t7"));
        }

        [Test]
        public void UnityDataRoundTrip()
        {
            var database = Import(File.ReadAllText(SamplePath("GateGuardSimple.unity.dialogue.json")));
            var graph = database.dialogues[0];
            var hub = (ChoiceNode)graph.FindNode("n_6eiqktybt5");
            hub.maxTotalPicks = 3;
            hub.limitReachedNext = "n_6eiqk6nsl8";
            hub.choices[2].isExit = true;
            hub.onEnterEventKey = "hub_entered";
            hub.editorPosition = new Vector2(10, 20);

            var json = DialogueJsonExporter.ToJson(database, true);
            var copy = Import(json);
            var copyHub = (ChoiceNode)copy.dialogues[0].FindNode("n_6eiqktybt5");
            Assert.AreEqual(3, copyHub.maxTotalPicks);
            Assert.AreEqual("n_6eiqk6nsl8", copyHub.limitReachedNext);
            Assert.IsTrue(copyHub.choices[2].isExit);
            Assert.AreEqual("hub_entered", copyHub.onEnterEventKey);
            Assert.AreEqual(new Vector2(10, 20), copyHub.editorPosition);
        }
    }

    public class ProcessorTests
    {
        private readonly List<Object> created = new();
        private DialogueSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<DialogueSettings>();
            created.Add(settings);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in created.Where(o => o != null))
                Object.DestroyImmediate(obj);
            created.Clear();
        }

        private DialogueGraph Load(string file)
        {
            var json = File.ReadAllText(Path.Combine(Application.dataPath, "DialogueSystem/Samples", file));
            var database = ScriptableObject.CreateInstance<DialogueDatabase>();
            created.Add(database);
            DialogueJsonImporter.Apply(database, DialogueJsonImporter.Parse(json));
            created.AddRange(database.dialogues);
            return database.dialogues[0];
        }

        private (DialogueProcessor processor, List<string> results) NewProcessor()
        {
            var processor = new DialogueProcessor(new DialogueVariableStore(), settings);
            var results = new List<string>();
            processor.Ended += (_, result) => results.Add(result ?? "<null>");
            return (processor, results);
        }

        private static List<string> Visible(DialogueProcessor processor)
            => processor.CurrentChoices.choices.Select(c => c.text).ToList();

        [Test]
        public void ActionAndConditionBranch()
        {
            var graph = Load("GateGuard.unity.dialogue.json");
            var (processor, results) = NewProcessor();

            processor.Start(graph);
            Assert.AreEqual(DialogueState.ShowingLine, processor.State);
            StringAssert.StartsWith("Dur!", processor.CurrentLine.text);

            processor.Advance();
            Assert.AreEqual("Government", processor.Variables.Get("status").ToString());
            // Condition compares with "government" (lower case) -> false branch.
            Assert.AreEqual("Sen burdan geçemen", processor.CurrentLine.text);

            processor.Advance();
            Assert.IsFalse(processor.IsRunning);
            CollectionAssert.AreEqual(new[] { "<null>" }, results);
        }

        [Test]
        public void OptionConditionAndMaxPicks()
        {
            var graph = Load("GateGuard.unity.dialogue.json");
            graph.startNodeId = "n_6eiqktybt5"; // Skip the action: status stays empty.
            var (processor, results) = NewProcessor();

            processor.Start(graph);
            Assert.AreEqual(2, processor.CurrentChoices.choices.Count, "conditional option hidden");

            processor.Variables.Set("status", "Government");
            processor.ChooseVisible(1); // "Şehirde neler oluyor?" maxPicks 1
            processor.Advance();
            CollectionAssert.AreEqual(new[] { "Sen kimsin?", "Sen benim kim olduğumu biliyor musun?" }, Visible(processor));

            processor.ChooseVisible(1);
            processor.Advance();
            CollectionAssert.AreEqual(new[] { "passed_gate" }, results);
        }

        [Test]
        public void AnswerLimitShowsOnlyExitOptions()
        {
            var graph = Load("GateGuardSimple.unity.dialogue.json");
            var hub = (ChoiceNode)graph.FindNode("n_6eiqktybt5");
            hub.maxTotalPicks = 2;
            hub.choices[2].isExit = true;
            var (processor, _) = NewProcessor();

            processor.Start(graph);
            processor.Advance();
            Assert.AreEqual(2, processor.CurrentChoices.answersLeft);

            processor.ChooseVisible(0);
            processor.Advance();
            Assert.AreEqual(1, processor.CurrentChoices.answersLeft);

            processor.ChooseVisible(0);
            processor.Advance();
            Assert.AreEqual(0, processor.CurrentChoices.answersLeft);
            CollectionAssert.AreEqual(new[] { "Geçmeme izin ver." }, Visible(processor));
        }

        [Test]
        public void AnswerLimitWithoutExitFollowsLimitPort()
        {
            var graph = Load("GateGuardSimple.unity.dialogue.json");
            var hub = (ChoiceNode)graph.FindNode("n_6eiqktybt5");
            hub.maxTotalPicks = 1;
            hub.limitReachedNext = "n_6eiqk6nsl8";
            var (processor, results) = NewProcessor();

            processor.Start(graph);
            processor.Advance();
            processor.ChooseVisible(0);
            processor.Advance(); // back to hub -> limit reached -> limit port line
            Assert.AreEqual("Peki. Başını belaya sokma.", processor.CurrentLine.text);
            processor.Advance();
            CollectionAssert.AreEqual(new[] { "passed_gate" }, results);
        }

        [Test]
        public void PickCountsResetPerRun()
        {
            var graph = Load("GateGuardSimple.unity.dialogue.json");
            var (processor, _) = NewProcessor();

            processor.Start(graph);
            processor.Advance();
            processor.ChooseVisible(1); // maxPicks 1 option
            processor.Advance();
            Assert.AreEqual(2, processor.CurrentChoices.choices.Count);

            processor.Start(graph);
            processor.Advance();
            Assert.AreEqual(3, processor.CurrentChoices.choices.Count);

            settings.pickCountScope = PickCountScope.PerSession;
            processor.ChooseVisible(1);
            processor.Start(graph);
            processor.Advance();
            Assert.AreEqual(2, processor.CurrentChoices.choices.Count, "remembered for the session");
        }

        [Test]
        public void InterpolatesVariables()
        {
            var processor = new DialogueProcessor(new DialogueVariableStore(), settings);
            processor.Variables.Set("name", "Emran");
            Assert.AreEqual("Hello Emran, {unknown}", processor.Interpolate("Hello {name}, {unknown}"));
        }

        [Test]
        public void EventKeysFire()
        {
            var graph = Load("GateGuardSimple.unity.dialogue.json");
            graph.FindNode("n_6eiqkm03t7").onEnterEventKey = "wolves";
            var (processor, _) = NewProcessor();
            var events = new List<string>();
            processor.EventTriggered += events.Add;

            processor.Start(graph);
            processor.Advance();
            processor.ChooseVisible(1);
            CollectionAssert.AreEqual(new[] { "wolves" }, events);
        }

        [Test]
        public void VariableStoreSaveLoad()
        {
            var store = new DialogueVariableStore();
            store.Set("a", "text");
            store.Set("b", 4);
            store.Set("c", true);
            var copy = new DialogueVariableStore();
            copy.LoadFromJson(store.SaveToJson());
            Assert.AreEqual("text", copy.Get("a").ToString());
            Assert.AreEqual(4d, copy.Get("b").numberValue);
            Assert.IsTrue(copy.Get("c").boolValue);
        }

        [Test]
        public void LoadAddsMissingDefaultsAgain()
        {
            var database = ScriptableObject.CreateInstance<DialogueDatabase>();
            database.variables.Add(new DialogueVariable { name = "status", type = DialogueValueType.String, value = "Citizen" });
            var store = new DialogueVariableStore();
            store.EnsureDefaults(database);
            store.LoadFromJson(new DialogueVariableStore().SaveToJson());
            store.EnsureDefaults(database);
            Assert.AreEqual("Citizen", store.Get("status").ToString());
            Object.DestroyImmediate(database);
        }
    }
}
