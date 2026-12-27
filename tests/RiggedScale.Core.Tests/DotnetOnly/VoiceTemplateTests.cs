using NUnit.Framework;
using RiggedScale.Core;

namespace RiggedScale.Tests
{
    public sealed class VoiceTemplateTests
    {
        [Test]
        public void WhitelistIncludesEveryCaptionAndNoTextInput()
        {
            Assert.AreEqual(17, Reaction.Rules.Length);
            foreach (var t in Reaction.Rules)
            {
                var r = Reaction.Create(t.Actor, t.Event, 330, 412, 17, 3, 91, 1, 2);
                Assert.AreEqual(t.Id, r.Id);
                Assert.AreEqual(t.Actor, r.Speaker);
                Assert.False(r.Caption.Contains("{"));
                StringAssert.StartsWith("{\"template_id\":\"" + t.Id + "\",\"params\":{", r.Body);
                StringAssert.DoesNotContain("text", r.Body);
                foreach (var c in r.Body) Assert.Less((int)c, 128);
                foreach (var c in r.Caption) Assert.True(HudFonts.Has(HudFont.Sans, c), r.Id + " " + c);
                Assert.Null(Reaction.Create(t.Actor, t.Event, -1, -1, -1, -1, -1, -1, -1));
            }
            Assert.Null(Reaction.Create("lender", "free text", 1, 1, 1, 1, 1, 1, 1));
            Assert.Null(Reaction.Create("lender", "success", 100000, 0, 1, 1, 0, 0, 1));
            Assert.False(Reaction.InRange("anything", 1));
        }
    }
}
