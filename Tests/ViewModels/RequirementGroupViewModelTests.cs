using Jamiras.Components;
using Moq;
using NUnit.Framework;
using RATools.Data;
using RATools.Parser;
using RATools.Services;
using RATools.ViewModels;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace RATools.Tests.ViewModels
{
    [TestFixture]
    class RequirementGroupViewModelTests
    {
        [Test]
        [TestCase("1=1", "2=2", "always_true()|always_true()")]
        [TestCase("1=1", "0=1", "always_true()|always_false()")]
        [TestCase("0xH1234=7", "0xH1234=7", "byte(0x001234) == 7|byte(0x001234) == 7")]
        [TestCase("0xH1234=7", "0xH2345=7", "byte(0x001234) == 7|byte(0x002345) == 7")]
        [TestCase("0xH1234=7", "0xH1234=6", "byte(0x001234) == 7|byte(0x001234) == 6")]
        [TestCase("0xH1234=7", "0x 1234=7", "byte(0x001234) == 7|word(0x001234) == 7")]
        [TestCase("0xH1234=7", "R:0xH1234=7", "byte(0x001234) == 7|never(byte(0x001234) == 7)")]
        [TestCase("0xH1234=7", "0xH1234=7.1.", "byte(0x001234) == 7|once(byte(0x001234) == 7)")]
        [TestCase("0xH1234=7_0xH1235=6", "0xH1234=6_R:0xH1235=7", // match by address
            "byte(0x001234) == 7|byte(0x001234) == 6\nbyte(0x001235) == 6|never(byte(0x001235) == 7)")]
        [TestCase("0xH1234=7_0xH1235=6", "0xH1234=6_R:0x 1235=7", // just a little too different
            "byte(0x001234) == 7|byte(0x001234) == 6\nbyte(0x001235) == 6|\n|never(word(0x001235) == 7)")]
        [TestCase("0xH1234=7_0xH1235=6", "0xH1234<7_0xH1238=2", // match first by address, second is unique
            "byte(0x001234) == 7|byte(0x001234) < 7\nbyte(0x001235) == 6|\n|byte(0x001238) == 2")]
        [TestCase("0xH1234=7_0xH1235=6", "0xH1235=6_0xH1234=7", // order changed (use left order)
            "byte(0x001234) == 7|byte(0x001234) == 7\nbyte(0x001235) == 6|byte(0x001235) == 6")]
        [TestCase("0xH1234=7_0xH1235=6", "0xH1235=6", // item added
            "byte(0x001234) == 7|\nbyte(0x001235) == 6|byte(0x001235) == 6")]
        [TestCase("0xH1234=7", "0xH1235=6_0xH1234=7", // item removed (keep original position of removed item)
            "|byte(0x001235) == 6\nbyte(0x001234) == 7|byte(0x001234) == 7")]
        [TestCase("P:0xH1234=7_P:0xH1235=6", "O:0xH1234=7_P:0xH1235=6", // unless(a||b) => unless(a) && unless(b)
            "unless(byte(0x001234) == 7)|OrNext byte(0x001234) == 7\nunless(byte(0x001235) == 6)|unless(byte(0x001235) == 6)")]
        [TestCase("0xH1234=7_0xH1235=6", "N:0xH1234=7_0xH1235=6", // AndNext a,b => a,b
            "byte(0x001234) == 7|AndNext byte(0x001234) == 7\nbyte(0x001235) == 6|byte(0x001235) == 6")]
        [TestCase("A:0xH1234*100_A:100*1_M:1=333", "A:0xH1234*100_M:101=333", // A*100+100+1=333 => A*100+101=333
            "byte(0x001234) * 100 + |byte(0x001234) * 100 + \n100 * 1 + |\nmeasured(1 == 333)|measured(101 == 333)")]
        [TestCase("A:0xH1234*100_M:101=333", "A:0xH1234*100_A:100*1_M:1=333", // A*100+101=333 => A*100+100+1=333
            "byte(0x001234) * 100 + |byte(0x001234) * 100 + \n|100 * 1 + \nmeasured(101 == 333)|measured(1 == 333)")]
        [TestCase("0xH1234=1_K:0xH2345_{recall}=3", "K:0xH2345_{recall}=3",
            "byte(0x001234) == 1|\nRemember byte(0x002345)|Remember byte(0x002345)\n{recall} == 3|{recall} == 3")]
        public void TestDiff(string leftSerialized, string rightSerialized, string expected)
        {
            var mockSettings = new Mock<ISettings>();
            mockSettings.Setup(s => s.HexValues).Returns(false);
            ServiceRepository.Reset();
            ServiceRepository.Instance.RegisterInstance(mockSettings.Object);

            var notes = new Dictionary<uint, CodeNote>();

            var builder = new AchievementBuilder();
            builder.ParseRequirements(Tokenizer.CreateTokenizer(leftSerialized));
            var leftRequirements = builder.ToAchievement().CoreRequirements;

            builder = new AchievementBuilder();
            builder.ParseRequirements(Tokenizer.CreateTokenizer(rightSerialized));
            var rightRequirements = builder.ToAchievement().CoreRequirements;

            var diff = new RequirementGroup.Diff(RequirementEx.Combine(leftRequirements), RequirementEx.Combine(rightRequirements));
            var vmRequirementGroup = new RequirementGroupViewModel("Group", diff.Requirements, NumberFormat.Decimal, notes);

            var strBuilder = new StringBuilder();
            foreach (var vmRequirement in vmRequirementGroup.Requirements)
            {
                var vmComparison = vmRequirement as RequirementComparisonViewModel;
                strBuilder.Append(vmComparison.Definition);
                strBuilder.Append('|');
                strBuilder.Append(vmComparison.OtherDefinition);
                strBuilder.Append('\n');
            }
            strBuilder.Length--;

            Assert.That(strBuilder.ToString(), Is.EqualTo(expected));
        }

        [TestCase("A:0xH1234/4_M:0=100", "byte(0x001234) / 4 + |\nmeasured(0 == 100)|")]
        public void TestDisplay(string serialized, string expected)
        {
            var mockSettings = new Mock<ISettings>();
            mockSettings.Setup(s => s.HexValues).Returns(false);
            ServiceRepository.Reset();
            ServiceRepository.Instance.RegisterInstance(mockSettings.Object);

            var notes = new Dictionary<uint, CodeNote>();

            var builder = new AchievementBuilder();
            builder.ParseRequirements(Tokenizer.CreateTokenizer(serialized));
            var leftRequirements = builder.ToAchievement().CoreRequirements;

            var diff = new RequirementGroup.Diff(RequirementEx.Combine(leftRequirements), null);
            var vmRequirementGroup = new RequirementGroupViewModel("Group", diff.Requirements, NumberFormat.Decimal, notes);

            var strBuilder = new StringBuilder();
            foreach (var vmRequirement in vmRequirementGroup.Requirements)
            {
                var vmComparison = vmRequirement as RequirementComparisonViewModel;
                strBuilder.Append(vmComparison.Definition);
                strBuilder.Append('|');
                strBuilder.Append(vmComparison.OtherDefinition);
                strBuilder.Append('\n');
            }
            strBuilder.Length--;

            ServiceRepository.Reset();

            Assert.That(strBuilder.ToString(), Is.EqualTo(expected));
        }

        [Test]
        [TestCase("I:0xX1000_I:0xX0068_0xH0004=1",  // nested pointer
            new[] { "[32-bit pointer] root\n+0x68 | [32-bit pointer] nested\n++0x4 | [8-bit] value" },
            new[] { "[32-bit pointer] root\n+0x68 | [32-bit pointer] nested\n++0x4 | [8-bit] value", "[32-bit pointer] nested\n+0x4 | [8-bit] value", "[8-bit] value" })]
        [TestCase("I:0xX1000_0xH0004=1_0xH2000=2",  // resets after pointer chain
            new[] { "[32-bit pointer] root\n+0x4 | [8-bit] hp", "unrelated" },
            new[] { "[32-bit pointer] root\n+0x4 | [8-bit] hp", "[8-bit] hp", "unrelated" })]
        public void TestNotes(string serialized, string[] notes, string[] expectedNotes)
        {
            var mockSettings = new Mock<ISettings>();
            mockSettings.Setup(s => s.HexValues).Returns(false);
            ServiceRepository.Reset();
            ServiceRepository.Instance.RegisterInstance(mockSettings.Object);

            var builder = new AchievementBuilder();
            builder.ParseRequirements(Tokenizer.CreateTokenizer(serialized));
            var requirements = builder.ToAchievement().CoreRequirements;

            // notes are for 0x1000, 0x2000, ...
            var notesDict = new Dictionary<uint, CodeNote>();
            for (int i = 0; i < notes.Length; i++)
            {
                uint address = (uint)(0x1000 * (i + 1));
                notesDict[address] = new CodeNote(address, notes[i]);
            }

            var vmRequirementGroup = new RequirementGroupViewModel("Group", requirements, NumberFormat.Decimal, notesDict);

            for (int i = 0; i < expectedNotes.Length; i++)
                Assert.That(vmRequirementGroup.Requirements.ElementAt(i).Notes, Is.EqualTo(expectedNotes[i]));
        }
    }
}
