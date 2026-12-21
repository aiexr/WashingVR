using NUnit.Framework;
using WashingVR.Core;

namespace WashingVR.Tests
{
    public sealed class ControlLayoutTests
    {
        [Test]
        public void DotAndShortcutSwapIsReflectedInBothPathsAndLabels()
        {
            var layout = new ControlLayout();
            var keyboard = ControlDevice.Keyboard;
            Assert.IsTrue(layout.Assign(keyboard, ControlLayout.Play, "8"));
            Assert.AreEqual("<Keyboard>/8", layout.Path(keyboard, ControlLayout.Play));
            Assert.AreEqual("Space", layout.Label(keyboard, ControlLayout.FirstDot + 7));
            Assert.IsTrue(layout.Assign(keyboard, ControlLayout.FirstDot, "a"));
            var next = new ControlLayout();
            Assert.IsTrue(next.Restore(keyboard, layout.Save(keyboard)));
            Assert.AreEqual("A", next.Label(keyboard, ControlLayout.FirstDot));
            Assert.AreEqual("<Keyboard>/space", next.Path(keyboard, ControlLayout.FirstDot + 7));
        }

        [TestCase(ControlDevice.Left, "LeftHand", "X")]
        [TestCase(ControlDevice.Right, "RightHand", "A")]
        public void TapRemapIsLocalToTheChosenController(ControlDevice device, string role, string primary)
        {
            var layout = new ControlLayout();
            var other = device == ControlDevice.Left ? ControlDevice.Right : ControlDevice.Left;
            string original = layout.Save(device);
            Assert.IsTrue(layout.Assign(device, ControlLayout.HandTap, "primaryButton"));
            Assert.AreEqual(primary, layout.Label(device, ControlLayout.HandTap));
            Assert.AreEqual("<XRController>{" + role + "}/triggerPressed", layout.Path(device, ControlLayout.HandLights));
            Assert.AreEqual(original, layout.Save(other));
            var next = new ControlLayout();
            Assert.IsTrue(next.Restore(device, layout.Save(device)));
            Assert.AreEqual(primary, next.Label(device, ControlLayout.HandTap));
            next.Reset(device);
            Assert.AreEqual(original, next.Save(device));
        }

        [TestCase("gripPressed,gripPressed,primaryButton,triggerPressed")]
        [TestCase("gripPressed,secondaryButton,primaryButton,devicePosition")]
        [TestCase("gripPressed")]
        [TestCase("")]
        public void InvalidPreferencesLeaveTheWorkingLayoutIntact(string saved)
        {
            var layout = new ControlLayout();
            var left = ControlDevice.Left;
            string before = layout.Save(left);
            Assert.IsFalse(layout.Restore(left, saved));
            Assert.AreEqual(before, layout.Save(left));
        }

        [Test]
        public void NavigationAndTrackingCannotBeAssignedAsKeyboardButtons()
        {
            var layout = new ControlLayout();
            foreach (string key in new[] { "tab", "escape", "enter", "f1", "f2", "upArrow", "devicePosition" })
                Assert.IsFalse(layout.Assign(ControlDevice.Keyboard, ControlLayout.Center, key));
            Assert.AreEqual("R", layout.Label(ControlDevice.Keyboard, ControlLayout.Center));
        }
    }
}
