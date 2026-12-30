using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace FeitianDesktop
{
    /// <summary>
    /// 单个全局快捷键绑定（组合修饰键 + Windows 虚拟键码 VK）。
    /// </summary>
    public class HotkeyBinding
    {
        public bool Ctrl { get; set; }
        public bool Alt { get; set; }
        public bool Shift { get; set; }
        public int VirtualKey { get; set; }

        public string ToDisplayString()
        {
            var parts = new List<string>();
            if (Ctrl) parts.Add("Ctrl");
            if (Alt) parts.Add("Alt");
            if (Shift) parts.Add("Shift");
            parts.Add(VkToName(VirtualKey));
            return string.Join(" + ", parts);
        }

        public static string VkToName(int vk)
        {
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x7B) return $"F{vk - 0x6F}";
            return vk switch
            {
                0x20 => "Space",
                0x1B => "Esc",
                _ => $"VK_0x{vk:X2}"
            };
        }
    }

    /// <summary>
    /// Windows 全局快捷键边沿检测器（基于 user32.dll GetAsyncKeyState）。
    /// 即使桌面透明覆盖层位于其他应用窗口之后且未获焦，依然能稳定响应快捷键。
    /// </summary>
    public class GlobalHotkeyManager
    {
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12;
        private const int VK_SHIFT = 0x10;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private readonly Dictionary<string, bool> _prevDown = new();

        private static bool IsKeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        private bool CheckTriggered(string id, HotkeyBinding b)
        {
            if (b == null || b.VirtualKey == 0) return false;
            bool active = IsKeyDown(b.VirtualKey)
                && (IsKeyDown(VK_CONTROL) == b.Ctrl)
                && (IsKeyDown(VK_MENU) == b.Alt)
                && (IsKeyDown(VK_SHIFT) == b.Shift);

            _prevDown.TryGetValue(id, out bool wasDown);
            _prevDown[id] = active;
            return active && !wasDown;
        }

        public void SyncCurrentKeyStates(AppConfig cfg)
        {
            if (cfg == null) return;
            CheckTriggered("TogglePause", cfg.TogglePause);
            CheckTriggered("TriggerSweep", cfg.TriggerSweep);
            CheckTriggered("TriggerRestore", cfg.TriggerRestore);
            CheckTriggered("ToggleVisibility", cfg.ToggleVisibility);
            CheckTriggered("ToggleConsole", cfg.ToggleConsole);
        }

        public string PollTriggeredAction(AppConfig cfg)
        {
            if (cfg == null) return null;
            string fired = null;
            if (CheckTriggered("TogglePause", cfg.TogglePause) && fired == null) fired = "TogglePause";
            if (CheckTriggered("TriggerSweep", cfg.TriggerSweep) && fired == null) fired = "TriggerSweep";
            if (CheckTriggered("TriggerRestore", cfg.TriggerRestore) && fired == null) fired = "TriggerRestore";
            if (CheckTriggered("ToggleVisibility", cfg.ToggleVisibility) && fired == null) fired = "ToggleVisibility";
            if (CheckTriggered("ToggleConsole", cfg.ToggleConsole) && fired == null) fired = "ToggleConsole";
            return fired;
        }

        public HotkeyBinding TryCaptureRebind()
        {
            bool ctrl = IsKeyDown(VK_CONTROL);
            bool alt = IsKeyDown(VK_MENU);
            bool shift = IsKeyDown(VK_SHIFT);
            for (int vk = 0x30; vk <= 0x7B; vk++)
            {
                if (vk > 0x5A && vk < 0x70) continue;
                if (IsKeyDown(vk))
                {
                    if (!ctrl && !alt && !shift && vk < 0x70) continue;
                    return new HotkeyBinding { Ctrl = ctrl, Alt = alt, Shift = shift, VirtualKey = vk };
                }
            }
            return null;
        }
    }
}
