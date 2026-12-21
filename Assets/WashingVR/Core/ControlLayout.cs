using System;

namespace WashingVR.Core
{
    public enum ControlDevice { Keyboard, Left, Right }

    // Each controller has its own tap and shortcuts. Keep the paths, labels and
    // persistence order together so the guide always describes the active layout.
    public sealed class ControlLayout
    {
        public const int Play = 0, Center = 1, Mode = 2, Lights = 3, FirstDot = 4;
        public const int HandShortcut = 0, HandMode = 1, HandLights = 2, HandTap = 3;
        static readonly string[] Keys = { "space", "r", "m", "l", "1", "2", "3", "4", "5", "6", "7", "8" };
        static readonly string[] Buttons = { "gripPressed", "secondaryButton", "primaryButton", "triggerPressed" };
        readonly string[][] bindings = new string[3][];

        public ControlLayout()
        {
            Reset(ControlDevice.Keyboard);
            Reset(ControlDevice.Left);
            Reset(ControlDevice.Right);
        }

        public void Reset(ControlDevice device) =>
            bindings[(int)device] = (string[])(device == ControlDevice.Keyboard ? Keys : Buttons).Clone();

        public static bool Allowed(ControlDevice device, string control)
        {
            if (device != ControlDevice.Keyboard) return Array.IndexOf(Buttons, control) >= 0;
            return control == "space" || (control?.Length == 1 &&
                ((control[0] >= 'a' && control[0] <= 'z') || (control[0] >= '0' && control[0] <= '9')));
        }

        public bool Assign(ControlDevice device, int slot, string control)
        {
            var row = bindings[(int)device];
            if ((uint)slot >= row.Length || !Allowed(device, control)) return false;
            int other = Array.IndexOf(row, control);
            if (other >= 0) row[other] = row[slot];
            row[slot] = control;
            return true;
        }

        public string Save(ControlDevice device) => string.Join(",", bindings[(int)device]);

        public bool Restore(ControlDevice device, string saved)
        {
            if (string.IsNullOrEmpty(saved)) return false;
            string[] row = saved.Split(',');
            if (row.Length != bindings[(int)device].Length) return false;
            for (int i = 0; i < row.Length; i++)
                if (!Allowed(device, row[i]) || Array.IndexOf(row, row[i]) != i) return false;
            bindings[(int)device] = row;
            return true;
        }

        public string Path(ControlDevice device, int slot)
        {
            string prefix = device == ControlDevice.Keyboard ? "<Keyboard>/" :
                device == ControlDevice.Left ? "<XRController>{LeftHand}/" : "<XRController>{RightHand}/";
            return prefix + bindings[(int)device][slot];
        }

        public string Label(ControlDevice device, int slot)
        {
            string control = bindings[(int)device][slot];
            switch (control)
            {
                case "space": return "Space";
                case "gripPressed": return "Grip";
                case "triggerPressed": return "Trigger";
                case "primaryButton": return device == ControlDevice.Left ? "X" : "A";
                case "secondaryButton": return device == ControlDevice.Left ? "Y" : "B";
                default: return control.ToUpperInvariant();
            }
        }
    }
}
