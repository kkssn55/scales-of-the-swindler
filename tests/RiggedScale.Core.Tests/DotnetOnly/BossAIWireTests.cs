using System;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    public class BossAIWireTests
    {
        [Test]
        public void StateContainsExactlyTheClosedSeventeenFields()
        {
            var run = BossAIStateTests.Fresh(1653727991);
            run.boss.displayName = "ignored";
            BossAIStateTests.Resolve(run, S2.Ice);
            var text = BossAIStateTests.Read(run).ToJson();
            Assert.That(text, Does.Not.Contain("ignored").And.Not.Contain("1653727991"));
            using var parsed = JsonDocument.Parse(text);
            var obj = parsed.RootElement;
            var fields = ("boss_id act deal_index debt_g debt_delta_last suspicion suspicion_delta_last last_outcome " +
                "streak_success streak_collapse tag_uses_act dominant_tag rewind_uses_run counter_active player_style " +
                "deals_left_act run_seed_bucket").Split(' ');
            CollectionAssert.AreEquivalent(fields, obj.EnumerateObject().Select(p => p.Name));
            foreach (var p in obj.EnumerateObject())
            {
                if (p.Name == "player_style") CollectionAssert.AreEquivalent(new[] { "greed", "caution", "variety" },
                    p.Value.EnumerateObject().Select(x => x.Name));
                else if (p.Name == "tag_uses_act")
                    CollectionAssert.AreEquivalent(new[] { "ice", "hollow" }, p.Value.EnumerateObject().Select(x => x.Name));
                else if (p.Name == "counter_active") Assert.DoesNotThrow(() => p.Value.GetBoolean());
                else if (p.Name == "boss_id" || p.Name == "dominant_tag" || p.Name == "last_outcome")
                    Assert.AreEqual(JsonValueKind.String, p.Value.ValueKind);
                else Assert.True(p.Value.TryGetInt32(out _), p.Name);
            }
            Assert.AreEqual("loan_shark", obj.GetProperty("boss_id").GetString());
            Assert.AreEqual(17, fields.Length);
        }
    }
}
