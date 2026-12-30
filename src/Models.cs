using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ClickBind
{
    public enum ClickAction
    {
        LeftClick = 0,
        RightClick = 1,
        DoubleClick = 2,
        MiddleClick = 3
    }

    public sealed class BindingGroup
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public uint SwitchModifiers { get; set; }
        public uint SwitchVirtualKey { get; set; }

        public int HotkeyId { get; set; }
        public string SwitchStatusText { get; set; }

        public BindingGroup()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "默认分组";
            SwitchStatusText = "未设置";
        }

        public BindingGroup Clone()
        {
            BindingGroup copy = new BindingGroup();
            copy.Id = Id;
            copy.Name = Name;
            copy.SwitchModifiers = SwitchModifiers;
            copy.SwitchVirtualKey = SwitchVirtualKey;
            copy.HotkeyId = HotkeyId;
            copy.SwitchStatusText = SwitchStatusText;
            return copy;
        }

        public bool HasSwitchHotkey
        {
            get { return SwitchVirtualKey != 0; }
        }

        public string SwitchHotkeyText
        {
            get { return NativeMethods.FormatHotkey(SwitchModifiers, SwitchVirtualKey); }
        }
    }

    public sealed class BindingPoint
    {
        public int X { get; set; }
        public int Y { get; set; }

        public BindingPoint()
        {
        }

        public BindingPoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        public BindingPoint Clone()
        {
            return new BindingPoint(X, Y);
        }

        public override string ToString()
        {
            return string.Format("({0}, {1})", X, Y);
        }
    }

    public sealed class BindingItem
    {
        public string Id { get; set; }
        public string GroupId { get; set; }
        public string Name { get; set; }
        public uint Modifiers { get; set; }
        public uint VirtualKey { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public bool IsCycleMode { get; set; }
        public List<BindingPoint> Points { get; set; }
        public ClickAction Action { get; set; }
        public bool RestoreCursor { get; set; }
        public bool Enabled { get; set; }

        public int HotkeyId { get; set; }
        public int NextCycleIndex { get; set; }
        public string StatusText { get; set; }

        public BindingItem()
        {
            Id = Guid.NewGuid().ToString("N");
            GroupId = "";
            Name = "";
            Points = new List<BindingPoint>();
            Action = ClickAction.LeftClick;
            RestoreCursor = true;
            Enabled = true;
            StatusText = "未注册";
        }

        public BindingItem Clone()
        {
            BindingItem copy = new BindingItem();
            copy.Id = Id;
            copy.GroupId = GroupId;
            copy.Name = Name;
            copy.Modifiers = Modifiers;
            copy.VirtualKey = VirtualKey;
            copy.X = X;
            copy.Y = Y;
            copy.IsCycleMode = IsCycleMode;
            copy.Points = new List<BindingPoint>();
            if (Points != null)
            {
                for (int i = 0; i < Points.Count; i++)
                {
                    copy.Points.Add(Points[i].Clone());
                }
            }
            copy.Action = Action;
            copy.RestoreCursor = RestoreCursor;
            copy.Enabled = Enabled;
            copy.HotkeyId = HotkeyId;
            copy.NextCycleIndex = NextCycleIndex;
            copy.StatusText = StatusText;
            return copy;
        }

        public List<BindingPoint> GetEffectivePoints()
        {
            if (IsCycleMode && Points != null && Points.Count > 0)
            {
                return Points;
            }
            List<BindingPoint> single = new List<BindingPoint>();
            single.Add(new BindingPoint(X, Y));
            return single;
        }

        public string HotkeyText
        {
            get { return NativeMethods.FormatHotkey(Modifiers, VirtualKey); }
        }

        public string CoordText
        {
            get
            {
                if (IsCycleMode && Points != null && Points.Count > 0)
                {
                    int next = (NextCycleIndex % Points.Count + Points.Count) % Points.Count;
                    return string.Format("循环{0}点 #{1}", Points.Count, next + 1);
                }
                return string.Format("({0}, {1})", X, Y);
            }
        }

        public string BuildCoordTooltip()
        {
            if (!IsCycleMode || Points == null || Points.Count == 0)
            {
                return string.Format("单点点击: ({0}, {1})", X, Y);
            }
            StringBuilder sb = new StringBuilder();
            int next = (NextCycleIndex % Points.Count + Points.Count) % Points.Count;
            sb.AppendFormat("多点循环（共 {0} 点，下次触发 #{1}）:", Points.Count, next + 1);
            for (int i = 0; i < Points.Count; i++)
            {
                sb.AppendLine();
                sb.AppendFormat("  #{0}  ({1}, {2}){3}", i + 1, Points[i].X, Points[i].Y, i == next ? "  ← 下次" : "");
            }
            return sb.ToString();
        }

        public string ActionText
        {
            get { return GetActionLabel(Action); }
        }

        public static string GetActionLabel(ClickAction action)
        {
            switch (action)
            {
                case ClickAction.LeftClick: return "左键单击";
                case ClickAction.RightClick: return "右键单击";
                case ClickAction.DoubleClick: return "左键双击";
                case ClickAction.MiddleClick: return "中键单击";
                default: return "左键单击";
            }
        }
    }

    public sealed class AppSettings
    {
        public bool ShowRipple { get; set; }
        public bool MinimizeToTray { get; set; }

        public AppSettings()
        {
            ShowRipple = true;
            MinimizeToTray = true;
        }
    }

    public sealed class AppConfig
    {
        public AppSettings Settings { get; set; }
        public List<BindingGroup> Groups { get; set; }
        public string ActiveGroupId { get; set; }
        public List<BindingItem> Bindings { get; set; }

        public AppConfig()
        {
            Settings = new AppSettings();
            Groups = new List<BindingGroup>();
            ActiveGroupId = "";
            Bindings = new List<BindingItem>();
        }

        public void EnsureValidGroups()
        {
            if (Groups == null)
            {
                Groups = new List<BindingGroup>();
            }
            if (Bindings == null)
            {
                Bindings = new List<BindingItem>();
            }

            if (Groups.Count == 0)
            {
                BindingGroup def = new BindingGroup();
                def.Name = "默认分组";
                Groups.Add(def);
            }

            HashSet<string> groupIds = new HashSet<string>();
            for (int i = 0; i < Groups.Count; i++)
            {
                if (string.IsNullOrEmpty(Groups[i].Id) || groupIds.Contains(Groups[i].Id))
                {
                    Groups[i].Id = Guid.NewGuid().ToString("N");
                }
                if (string.IsNullOrEmpty(Groups[i].Name))
                {
                    Groups[i].Name = "分组 " + (i + 1).ToString();
                }
                groupIds.Add(Groups[i].Id);
            }

            string fallbackId = Groups[0].Id;
            for (int i = 0; i < Bindings.Count; i++)
            {
                if (string.IsNullOrEmpty(Bindings[i].GroupId) || !groupIds.Contains(Bindings[i].GroupId))
                {
                    Bindings[i].GroupId = fallbackId;
                }
                if (Bindings[i].Points == null)
                {
                    Bindings[i].Points = new List<BindingPoint>();
                }
                if (Bindings[i].IsCycleMode && Bindings[i].Points.Count == 0)
                {
                    Bindings[i].Points.Add(new BindingPoint(Bindings[i].X, Bindings[i].Y));
                }
            }

            if (string.IsNullOrEmpty(ActiveGroupId) || !groupIds.Contains(ActiveGroupId))
            {
                ActiveGroupId = fallbackId;
            }
        }

        public BindingGroup GetGroupById(string groupId)
        {
            for (int i = 0; i < Groups.Count; i++)
            {
                if (Groups[i].Id == groupId)
                {
                    return Groups[i];
                }
            }
            return Groups.Count > 0 ? Groups[0] : null;
        }

        public BindingGroup GetActiveGroup()
        {
            EnsureValidGroups();
            return GetGroupById(ActiveGroupId);
        }

        public List<BindingItem> GetBindingsInGroup(string groupId)
        {
            List<BindingItem> result = new List<BindingItem>();
            for (int i = 0; i < Bindings.Count; i++)
            {
                if (Bindings[i].GroupId == groupId)
                {
                    result.Add(Bindings[i]);
                }
            }
            return result;
        }

        public int CountBindingsInGroup(string groupId)
        {
            int count = 0;
            for (int i = 0; i < Bindings.Count; i++)
            {
                if (Bindings[i].GroupId == groupId)
                {
                    count++;
                }
            }
            return count;
        }
    }

    internal static class ConfigStore
    {
        public static string GetConfigPath()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(exeDir, "clickbind.ini");
        }

        public static AppConfig Load(string path)
        {
            AppConfig config = new AppConfig();
            if (!File.Exists(path))
            {
                config.EnsureValidGroups();
                return config;
            }

            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            string section = "";
            BindingGroup currentGroup = null;
            BindingItem currentBinding = null;

            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i].Trim();
                if (raw.Length == 0 || raw.StartsWith(";") || raw.StartsWith("#"))
                {
                    continue;
                }

                if (raw.StartsWith("[") && raw.EndsWith("]"))
                {
                    if (currentGroup != null)
                    {
                        config.Groups.Add(currentGroup);
                        currentGroup = null;
                    }
                    if (currentBinding != null)
                    {
                        config.Bindings.Add(currentBinding);
                        currentBinding = null;
                    }

                    section = raw.Substring(1, raw.Length - 2).Trim().ToLowerInvariant();
                    if (section == "group")
                    {
                        currentGroup = new BindingGroup();
                    }
                    else if (section == "binding")
                    {
                        currentBinding = new BindingItem();
                    }
                    continue;
                }

                int eq = raw.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                string key = raw.Substring(0, eq).Trim().ToLowerInvariant();
                string val = raw.Substring(eq + 1);

                if (section == "settings")
                {
                    bool bVal;
                    if (key == "showripple" && bool.TryParse(val, out bVal))
                    {
                        config.Settings.ShowRipple = bVal;
                    }
                    else if (key == "minimizetotray" && bool.TryParse(val, out bVal))
                    {
                        config.Settings.MinimizeToTray = bVal;
                    }
                    else if (key == "activegroupid")
                    {
                        config.ActiveGroupId = val.Trim();
                    }
                }
                else if (section == "group" && currentGroup != null)
                {
                    ApplyGroupField(currentGroup, key, val);
                }
                else if (section == "binding" && currentBinding != null)
                {
                    ApplyBindingField(currentBinding, key, val);
                }
            }

            if (currentGroup != null)
            {
                config.Groups.Add(currentGroup);
            }
            if (currentBinding != null)
            {
                config.Bindings.Add(currentBinding);
            }

            config.EnsureValidGroups();
            return config;
        }

        private static void ApplyGroupField(BindingGroup group, string key, string val)
        {
            uint uVal;
            switch (key)
            {
                case "id":
                    if (val.Trim().Length > 0) group.Id = val.Trim();
                    break;
                case "name":
                    group.Name = UnescapeValue(val);
                    break;
                case "switchmodifiers":
                    if (uint.TryParse(val, out uVal)) group.SwitchModifiers = uVal;
                    break;
                case "switchvk":
                    if (uint.TryParse(val, out uVal)) group.SwitchVirtualKey = uVal;
                    break;
            }
        }

        private static void ApplyBindingField(BindingItem item, string key, string val)
        {
            int iVal;
            uint uVal;
            bool bVal;

            switch (key)
            {
                case "id":
                    if (val.Trim().Length > 0) item.Id = val.Trim();
                    break;
                case "groupid":
                    item.GroupId = val.Trim();
                    break;
                case "name":
                    item.Name = UnescapeValue(val);
                    break;
                case "modifiers":
                    if (uint.TryParse(val, out uVal)) item.Modifiers = uVal;
                    break;
                case "vk":
                    if (uint.TryParse(val, out uVal)) item.VirtualKey = uVal;
                    break;
                case "x":
                    if (int.TryParse(val, out iVal)) item.X = iVal;
                    break;
                case "y":
                    if (int.TryParse(val, out iVal)) item.Y = iVal;
                    break;
                case "mode":
                    item.IsCycleMode = string.Equals(val.Trim(), "cycle", StringComparison.OrdinalIgnoreCase);
                    break;
                case "points":
                    item.Points = ParsePoints(val);
                    break;
                case "action":
                    if (int.TryParse(val, out iVal) && Enum.IsDefined(typeof(ClickAction), iVal))
                    {
                        item.Action = (ClickAction)iVal;
                    }
                    break;
                case "restorecursor":
                    if (bool.TryParse(val, out bVal)) item.RestoreCursor = bVal;
                    break;
                case "enabled":
                    if (bool.TryParse(val, out bVal)) item.Enabled = bVal;
                    break;
            }
        }

        public static void Save(string path, AppConfig config)
        {
            config.EnsureValidGroups();

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; ClickBind 配置文件 (UTF-8)");
            sb.AppendLine("[settings]");
            sb.AppendLine("showRipple=" + config.Settings.ShowRipple.ToString());
            sb.AppendLine("minimizeToTray=" + config.Settings.MinimizeToTray.ToString());
            sb.AppendLine("activeGroupId=" + config.ActiveGroupId);

            for (int i = 0; i < config.Groups.Count; i++)
            {
                BindingGroup group = config.Groups[i];
                sb.AppendLine();
                sb.AppendLine("[group]");
                sb.AppendLine("id=" + group.Id);
                sb.AppendLine("name=" + EscapeValue(group.Name));
                sb.AppendLine("switchModifiers=" + group.SwitchModifiers.ToString());
                sb.AppendLine("switchVk=" + group.SwitchVirtualKey.ToString());
            }

            for (int i = 0; i < config.Bindings.Count; i++)
            {
                BindingItem item = config.Bindings[i];
                sb.AppendLine();
                sb.AppendLine("[binding]");
                sb.AppendLine("id=" + item.Id);
                sb.AppendLine("groupId=" + item.GroupId);
                sb.AppendLine("name=" + EscapeValue(item.Name));
                sb.AppendLine("modifiers=" + item.Modifiers.ToString());
                sb.AppendLine("vk=" + item.VirtualKey.ToString());
                sb.AppendLine("x=" + item.X.ToString());
                sb.AppendLine("y=" + item.Y.ToString());
                if (item.IsCycleMode && item.Points != null && item.Points.Count > 0)
                {
                    sb.AppendLine("mode=cycle");
                    sb.AppendLine("points=" + SerializePoints(item.Points));
                }
                sb.AppendLine("action=" + ((int)item.Action).ToString());
                sb.AppendLine("restoreCursor=" + item.RestoreCursor.ToString());
                sb.AppendLine("enabled=" + item.Enabled.ToString());
            }

            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Replace(tempPath, path, null);
            }
            else
            {
                File.Move(tempPath, path);
            }
        }

        private static List<BindingPoint> ParsePoints(string raw)
        {
            List<BindingPoint> list = new List<BindingPoint>();
            if (string.IsNullOrEmpty(raw))
            {
                return list;
            }

            string[] tokens = raw.Split(';');
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i].Trim();
                if (token.Length == 0)
                {
                    continue;
                }
                string[] parts = token.Split(',');
                if (parts.Length != 2)
                {
                    continue;
                }
                int px;
                int py;
                if (int.TryParse(parts[0].Trim(), out px) && int.TryParse(parts[1].Trim(), out py))
                {
                    list.Add(new BindingPoint(px, py));
                }
            }
            return list;
        }

        private static string SerializePoints(List<BindingPoint> points)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < points.Count; i++)
            {
                if (i > 0) sb.Append(';');
                sb.Append(points[i].X.ToString());
                sb.Append(',');
                sb.Append(points[i].Y.ToString());
            }
            return sb.ToString();
        }

        private static string EscapeValue(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "";
            }
            return value.Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n");
        }

        private static string UnescapeValue(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "";
            }
            StringBuilder sb = new StringBuilder(value.Length);
            bool escaping = false;
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                if (escaping)
                {
                    if (ch == 'n') sb.Append('\n');
                    else if (ch == 'r') sb.Append('\r');
                    else sb.Append(ch);
                    escaping = false;
                }
                else if (ch == '\\')
                {
                    escaping = true;
                }
                else
                {
                    sb.Append(ch);
                }
            }
            if (escaping)
            {
                sb.Append('\\');
            }
            return sb.ToString();
        }
    }

    internal static class ClickExecutor
    {
        private static readonly object SyncLock = new object();

        public static bool PerformClick(int x, int y, ClickAction action, bool restoreCursor, uint waitModifiers, Action onBeforeClick)
        {
            if (waitModifiers != 0)
            {
                int waited = 0;
                while (waited < 300 && NativeMethods.AreModifiersDown(waitModifiers))
                {
                    Thread.Sleep(15);
                    waited += 15;
                }
            }

            if (onBeforeClick != null)
            {
                onBeforeClick();
            }

            lock (SyncLock)
            {
                NativeMethods.POINT original;
                bool hasOriginal = NativeMethods.GetCursorPos(out original);

                NativeMethods.SetCursorPos(x, y);
                Thread.Sleep(8);

                bool ok = SendMouseAction(action);

                if (restoreCursor && hasOriginal)
                {
                    Thread.Sleep(24);
                    NativeMethods.SetCursorPos(original.X, original.Y);
                }

                return ok;
            }
        }

        private static bool SendMouseAction(ClickAction action)
        {
            switch (action)
            {
                case ClickAction.LeftClick:
                    return SendPair(NativeMethods.MOUSEEVENTF_LEFTDOWN, NativeMethods.MOUSEEVENTF_LEFTUP);
                case ClickAction.RightClick:
                    return SendPair(NativeMethods.MOUSEEVENTF_RIGHTDOWN, NativeMethods.MOUSEEVENTF_RIGHTUP);
                case ClickAction.MiddleClick:
                    return SendPair(NativeMethods.MOUSEEVENTF_MIDDLEDOWN, NativeMethods.MOUSEEVENTF_MIDDLEUP);
                case ClickAction.DoubleClick:
                    bool first = SendPair(NativeMethods.MOUSEEVENTF_LEFTDOWN, NativeMethods.MOUSEEVENTF_LEFTUP);
                    Thread.Sleep(35);
                    bool second = SendPair(NativeMethods.MOUSEEVENTF_LEFTDOWN, NativeMethods.MOUSEEVENTF_LEFTUP);
                    return first && second;
                default:
                    return false;
            }
        }

        private static bool SendPair(uint downFlag, uint upFlag)
        {
            NativeMethods.INPUT[] inputs = new NativeMethods.INPUT[2];
            inputs[0].type = NativeMethods.INPUT_MOUSE;
            inputs[0].U.mi.dwFlags = downFlag;
            inputs[1].type = NativeMethods.INPUT_MOUSE;
            inputs[1].U.mi.dwFlags = upFlag;

            int size = Marshal.SizeOf(typeof(NativeMethods.INPUT));
            uint sent = NativeMethods.SendInput(2, inputs, size);
            return sent == 2;
        }
    }

    internal static class IconFactory
    {
        public static Icon CreateAppIcon()
        {
            const int size = 32;
            using (Bitmap bmp = new Bitmap(size, size))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (GraphicsPath bg = RoundedRect(new Rectangle(1, 1, size - 2, size - 2), 8))
                using (LinearGradientBrush brush = new LinearGradientBrush(
                    new Rectangle(0, 0, size, size),
                    Color.FromArgb(37, 99, 235),
                    Color.FromArgb(29, 78, 216),
                    45f))
                {
                    g.FillPath(brush, bg);
                }

                using (Pen ring = new Pen(Color.White, 2.2f))
                {
                    g.DrawEllipse(ring, 8, 8, 16, 16);
                    g.DrawLine(ring, 16, 4.5f, 16, 10);
                    g.DrawLine(ring, 16, 22, 16, 27.5f);
                    g.DrawLine(ring, 4.5f, 16, 10, 16);
                    g.DrawLine(ring, 22, 16, 27.5f, 16);
                }

                using (SolidBrush dot = new SolidBrush(Color.FromArgb(147, 197, 253)))
                {
                    g.FillEllipse(dot, 13.5f, 13.5f, 5f, 5f);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
