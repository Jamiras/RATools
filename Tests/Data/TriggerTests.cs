using NUnit.Framework;
using System.Linq;

namespace RATools.Data.Tests
{
    [TestFixture]
    class TriggerTests
    {

        [Test]
        [TestCase("1=1")]
        [TestCase("0xH1234!=d0xH1234")]
        [TestCase("M:0x 0012=77")]
        [TestCase("0xX1000=6_0xL1004=11")]
        [TestCase("A:6_0xW1234>p0xW1234")]
        [TestCase("0xX1000=6S0xL1004=11S0xL1004=12")]
        public void TestSerialize(string input)
        {
            var trigger = Trigger.Deserialize(input);
            var output = trigger.Serialize(new SerializationContext {  AddressWidth = 4 });
            Assert.That(output, Is.EqualTo(input));
        }

        [Test]
        [TestCase("", "1=1")]
        [TestCase("S0xR1004=1S0xQ1004=1", "1=1S0xR1004=1S0xQ1004=1")]
        [TestCase("0xh12!=h23", "0xH0012!=35")]
        public void TestSerializeModifies(string input, string expected)
        {
            var trigger = Trigger.Deserialize(input);
            var output = trigger.Serialize(new SerializationContext { AddressWidth = 4 });
            Assert.That(output, Is.EqualTo(expected));
        }

        [Test]
        public void TestDeserializeRememberRecall()
        {
            var trigger = Trigger.Deserialize("K:0xH1234*2_{recall}>0_K:0x2345*4_P:{recall}>3_0xH1234={recall}");
            Assert.That(trigger.Core.Requirements.Count(), Is.EqualTo(5));
            Assert.That(trigger.Core.Requirements.ElementAt(1).Left.Value, Is.EqualTo(1));
            Assert.That(trigger.Core.Requirements.ElementAt(3).Left.Value, Is.EqualTo(3));
            Assert.That(trigger.Core.Requirements.ElementAt(4).Right.Value, Is.EqualTo(1));
        }
    }
}
