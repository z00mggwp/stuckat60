using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

[assembly: System.Reflection.AssemblyTitle("stuckat60")]
[assembly: System.Reflection.AssemblyVersion("0.1.0.0")]

namespace StuckAt60
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            string demo = Value(args, "--demo"), picture = Value(args, "--picture");
            if (picture != null)
            {
                // or nothing is drawn while no screen is connected
                AppContext.SetSwitch("Switch.System.Windows.Media.ShouldRenderEvenWhenNoDisplayDevicesAreAvailable", true);
                RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            }
            var app = new Application();
            app.DispatcherUnhandledException += (s, e) =>
            {
                e.Handled = true;
                MessageBox.Show(e.Exception.Message, "stuckat60", MessageBoxButton.OK, MessageBoxImage.Error);
            };
            var window = new MainWindow(demo);
            if (picture == null) return app.Run(window);
            window.SaveTo(picture);
            return 0;
        }

        static string Value(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }

    class MainWindow : Window
    {
        static readonly Brush Ink = Solid(0x14, 0x18, 0x16), Paper = Brushes.White, Quiet = Solid(0x55, 0x5E, 0x5A), Line = Solid(0xD5, 0xDA, 0xD7);
        static readonly Brush Stuck = Solid(0xFF, 0x7A, 0x52), Good = Solid(0x4F, 0xC9, 0x8E), Unsure = Solid(0xF5, 0xC8, 0x3B), Neutral = Solid(0xC3, 0xCC, 0xD1);
        static readonly FontFamily Technical = new FontFamily("Bahnschrift, Segoe UI"), Text = new FontFamily("Segoe UI");

        readonly string demo;
        readonly Grid root = new Grid();
        readonly DispatcherTimer countdown = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        List<Display> displays = new List<Display>();
        int chosen, left;
        bool showModes;
        Action goBack;
        string message;
        ScrollViewer below;

        public MainWindow(string demo)
        {
            this.demo = demo;
            Title = "stuckat60";
            Width = 940; Height = 760; MinWidth = 640; MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Paper; Foreground = Ink; FontFamily = Text; FontSize = 15;
            UseLayoutRounding = true;
            Content = root;
            countdown.Tick += (s, e) => { if (--left <= 0) Undo("Nobody answered, so the old rate is back."); else Draw(); };
            Closing += (s, e) => { if (goBack != null) Undo(null); };
            KeyDown += (s, e) =>
            {
                if (e.Key == Key.F5 && goBack == null) { message = null; Reload(); }
                if (e.Key == Key.Escape && goBack != null) Undo(null);
            };
            Reload();
        }

        void Reload()
        {
            string device = chosen < displays.Count ? displays[chosen].Device : null;
            try { displays = demo == null ? Displays.Read() : Demo.Make(demo); }
            catch (Win32Exception ex)
            {
                displays = new List<Display>();
                message = ex.NativeErrorCode == 5 ? "Windows only shows the monitors to programs that run on the computer itself, not in a remote session." : ex.Message;
            }
            chosen = Math.Max(0, displays.FindIndex(d => d.Device == device));
            // Start with the monitor that has a problem
            if (device == null && displays.Count > 0) chosen = Math.Max(0, displays.FindIndex(d => Doctor.Examine(d).Cause != Cause.Fine));
            Draw();
        }

        void Draw()
        {
            // Everything is made anew, so the place in the text and the button with the focus are kept by hand
            double offset = below == null ? 0 : below.VerticalOffset;
            var focused = Keyboard.FocusedElement as Button;
            object tag = focused == null || !root.IsAncestorOf(focused) ? null : focused.Tag;
            root.Children.Clear();
            root.RowDefinitions.Clear();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            if (displays.Count == 0) { DrawEmpty(); return; }
            var d = displays[chosen];
            var x = Doctor.Examine(d);
            root.Children.Add(Field(d, x));
            below = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = Answer(d, x), Focusable = false };
            Grid.SetRow(below, 1);
            root.Children.Add(below);
            root.UpdateLayout();
            below.ScrollToVerticalOffset(offset);
            if (tag != null) FocusOn(root, tag);
        }

        static bool FocusOn(DependencyObject parent, object tag)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                var button = child as Button;
                if (button != null && Equals(button.Tag, tag)) return button.Focus();
                if (FocusOn(child, tag)) return true;
            }
            return false;
        }

        void DrawEmpty()
        {
            var p = new StackPanel { Margin = new Thickness(40), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 520 };
            p.Children.Add(Label("No monitor to look at", 30, Ink, Technical));
            p.Children.Add(Label(message ?? "Windows reports no active monitor.", 16, Quiet, Text, 10));
            var again = Press("Look again", true, () => { message = null; Reload(); });
            again.Margin = new Thickness(-3.5, 22, 0, 0);
            p.Children.Add(again);
            Grid.SetRowSpan(p, 2);
            root.Children.Add(p);
        }

        // The coloured field: seen from the couch, it already says how things are
        UIElement Field(Display d, Diagnosis x)
        {
            var p = new StackPanel { Margin = new Thickness(40, 20, 40, 26) };
            var top = new DockPanel { Margin = new Thickness(-3.5, 0, -3.5, 0) };
            var again = Press("Look again", false, () => { message = null; Reload(); });
            again.ToolTip = "F5";
            again.Margin = new Thickness(0);
            again.IsEnabled = goBack == null;
            DockPanel.SetDock(again, Dock.Right);
            top.Children.Add(again);
            var names = new WrapPanel();
            for (int i = 0; i < displays.Count; i++) names.Children.Add(Tab(i));
            top.Children.Add(names);
            p.Children.Add(top);

            bool faster = x.BestHz > d.Hz + 1.5;
            var numbers = new WrapPanel { Margin = new Thickness(-5, 4, 0, 0) };
            numbers.Children.Add(Label(Number(d.Hz), 136, Ink, Technical, 0, FontWeights.Bold));
            var beside = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(16, 0, 0, 23) };
            if (faster) beside.Children.Add(Label("of " + Number(x.BestHz), 44, Ink, Technical));
            beside.Children.Add(Label("pictures a second", 17, Ink, Text, 0, FontWeights.SemiBold));
            beside.Children.Add(Label(string.Format("{0} x {1}{2}{3}", d.Width, d.Height, PlugName(d.Plug), d.Duplicated ? ", duplicated" : ""), 15, Ink, Text));
            numbers.Children.Add(beside);
            p.Children.Add(numbers);
            p.Children.Add(new Strip(d.Hz, faster ? x.BestHz : 0, Ink) { Margin = new Thickness(0, 6, 0, 0) });
            Brush color = x.Cause == Cause.Fine ? Good : x.Cause == Cause.NotChosen || x.Cause == Cause.NotOffered ? Stuck : x.Cause == Cause.Virtual ? Neutral : Unsure;
            return new Border { Background = color, Child = p };
        }

        UIElement Tab(int i)
        {
            bool on = i == chosen;
            var b = new Button { Template = Shape(on ? Ink : Brushes.Transparent, on ? Ink : Brushes.Transparent), Foreground = on ? Paper : Ink, Content = displays[i].Name, FontSize = 15, FontFamily = Text,
                FontWeight = FontWeights.SemiBold, Padding = new Thickness(14, 7, 14, 8), Margin = new Thickness(0, 0, 6, 0), Cursor = Cursors.Hand, IsEnabled = goBack == null || on };
            AutomationProperties.SetName(b, displays[i].Name + (on ? ", shown" : ""));
            b.Tag = "tab" + i;
            b.Click += (s, e) => { chosen = i; message = null; Draw(); };
            return b;
        }

        UIElement Answer(Display d, Diagnosis x)
        {
            var p = new StackPanel { Margin = new Thickness(40, 28, 40, 32), MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Left };
            if (goBack != null)
            {
                p.Children.Add(Label("Do you see this at " + Number(d.Hz) + " Hz?", 27, Ink, Technical));
                p.Children.Add(Label("The old rate comes back by itself in " + left + " seconds.", 16, Quiet, Text, 8));
                var both = new WrapPanel { Margin = new Thickness(-3.5, 20, 0, 0) };
                var keep = Press("Keep " + Number(d.Hz) + " Hz", true, Keep);
                both.Children.Add(keep);
                both.Children.Add(Press("Go back", false, () => Undo(null)));
                p.Children.Add(both);
                keep.Loaded += (s, e) => keep.Focus();
                return p;
            }
            if (message != null)
                p.Children.Add(new Border { Background = Solid(0xED, 0xF0, 0xEE), Padding = new Thickness(14, 10, 14, 11), Margin = new Thickness(0, 0, 0, 22), Child = Label(message, 15, Ink, Text) });
            p.Children.Add(Label(x.Title, 27, Ink, Technical));
            p.Children.Add(Label(x.Why, 16, Quiet, Text, 8));
            for (int i = 0; i < x.Steps.Count; i++)
            {
                var row = new DockPanel { Margin = new Thickness(0, i == 0 ? 22 : 12, 0, 0) };
                var number = Label((i + 1).ToString(), 18, Ink, Technical, 0, FontWeights.Bold);
                number.Width = 28;
                DockPanel.SetDock(number, Dock.Left);
                row.Children.Add(number);
                row.Children.Add(Label(x.Steps[i], 16, Ink, Text));
                p.Children.Add(row);
            }
            var buttons = new WrapPanel { Margin = new Thickness(-3.5, 24, 0, 0) };
            if (x.CanSet != null) buttons.Children.Add(Press("Switch to " + Number(x.CanSet.Hz) + " Hz", true, () => Switch(d, x.CanSet)));
            var modes = Press(showModes ? "Hide the modes" : "Show all modes", false, () => { showModes = !showModes; Draw(); if (showModes) below.ScrollToVerticalOffset(below.VerticalOffset + 200); });
            modes.Tag = "modes";
            buttons.Children.Add(modes);
            buttons.Children.Add(Press("Copy as text", false, () => Copy(d, x)));
            p.Children.Add(buttons);
            if (showModes) p.Children.Add(Modes(d));
            return p;
        }

        UIElement Modes(Display d)
        {
            var g = new Grid { Margin = new Thickness(0, 26, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            foreach (int w in new[] { 150, 300, 300 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
            Action<int, int, TextBlock> put = (row, column, t) =>
            {
                while (g.RowDefinitions.Count <= row) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                t.Margin = new Thickness(0, 6, 16, 7);
                Grid.SetRow(t, row); Grid.SetColumn(t, column);
                g.Children.Add(t);
            };
            put(0, 0, Label("Resolution", 14, Quiet, Text));
            put(0, 1, Label("The monitor says", 14, Quiet, Text));
            put(0, 2, Label("Windows offers", 14, Quiet, Text));
            int r = 1;
            foreach (var size in Sizes(d))
            {
                var line = new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0) };
                Grid.SetRow(line, r); Grid.SetColumnSpan(line, 3);
                bool now = size.Item1 == d.Width && size.Item2 == d.Height;
                put(r, 0, Label(size.Item1 + " x " + size.Item2, 15, Ink, Text, 0, now ? FontWeights.Bold : FontWeights.Normal));
                put(r, 1, Label(d.Edid == null ? "nothing" : Rates(d.Edid.Modes, size), 15, Ink, Text));
                put(r, 2, Label(Rates(d.Offered, size), 15, Ink, Text));
                g.Children.Add(line);
                r++;
            }
            return g;
        }

        static IEnumerable<Tuple<int, int>> Sizes(Display d)
        {
            return d.Offered.Concat(d.Edid == null ? new List<Mode>() : d.Edid.Modes).Where(m => !m.Interlaced && m.Height >= 720)
                .Select(m => Tuple.Create(m.Width, m.Height)).Distinct().OrderByDescending(s => (long)s.Item1 * s.Item2);
        }

        static string Rates(IEnumerable<Mode> modes, Tuple<int, int> size)
        {
            var all = modes.Where(m => !m.Interlaced && m.Width == size.Item1 && m.Height == size.Item2).Select(m => (int)Math.Round(m.Hz)).Distinct().OrderByDescending(h => h).ToList();
            return all.Count == 0 ? "nothing" : string.Join(", ", all) + " Hz";
        }

        void Switch(Display d, Mode to)
        {
            int before = d.Offered.Where(m => m.Width == d.Width && m.Height == d.Height).OrderBy(m => Math.Abs(m.Hz - d.Hz)).Select(m => (int)m.Hz).First();
            try { if (demo == null) Displays.Set(d.Device, to.Width, to.Height, (int)to.Hz, false); }
            catch (InvalidOperationException ex) { message = ex.Message; Draw(); return; }
            goBack = () => { if (demo == null) Displays.Set(d.Device, to.Width, to.Height, before, false); };
            keepIt = () => { if (demo == null) Displays.Set(d.Device, to.Width, to.Height, (int)to.Hz, true); };
            left = 15;
            message = null;
            Reload();
            if (demo != null) { displays[chosen].Hz = to.Hz; Draw(); }
            countdown.Start();
        }

        Action keepIt;

        void Keep()
        {
            countdown.Stop();
            goBack = null;
            try { keepIt(); message = "Saved. Windows will use this rate from now on."; }
            catch (InvalidOperationException ex) { message = ex.Message; }
            double hz = displays[chosen].Hz;
            Reload();
            if (demo != null) { displays[chosen].Hz = hz; Draw(); }
        }

        void Undo(string why)
        {
            countdown.Stop();
            var back = goBack;
            goBack = null;
            message = why;
            try { if (back != null) back(); }
            catch (InvalidOperationException ex) { message = ex.Message; }
            Reload();
        }

        void Copy(Display d, Diagnosis x)
        {
            var t = new StringBuilder();
            t.AppendLine(d.Name + PlugName(d.Plug));
            t.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0} x {1} at {2:0.##} Hz", d.Width, d.Height, d.Hz));
            t.AppendLine(x.Title).AppendLine(x.Why).AppendLine();
            foreach (var s in Sizes(d)) t.AppendLine(string.Format("{0} x {1}: monitor {2}; Windows {3}", s.Item1, s.Item2, d.Edid == null ? "nothing" : Rates(d.Edid.Modes, s), Rates(d.Offered, s)));
            try { Clipboard.SetText(t.ToString()); message = "Copied. There is no serial number in it."; }
            catch (System.Runtime.InteropServices.COMException) { message = "Another program is using the clipboard. Please try again."; }
            Draw();
        }

        static string PlugName(Plug p)
        {
            return p == Plug.Hdmi ? ", HDMI" : p == Plug.DisplayPort ? ", DisplayPort or USB-C" : p == Plug.Dvi ? ", DVI" : p == Plug.Vga ? ", VGA" : p == Plug.BuiltIn ? ", built in" : p == Plug.Virtual ? ", virtual" : "";
        }

        static string Number(double hz) { return Math.Round(hz).ToString(CultureInfo.InvariantCulture); }

        static Brush Solid(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        static TextBlock Label(string text, double size, Brush color, FontFamily font, double above = 0, FontWeight? weight = null)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = color, FontFamily = font, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, above, 0, 0),
                FontWeight = weight ?? FontWeights.Normal, LineHeight = size < 40 ? size * 1.4 : double.NaN };
        }

        static Button Press(string text, bool main, Action action)
        {
            var b = new Button { Content = text, Template = Shape(main ? Ink : Brushes.Transparent, Ink), Foreground = main ? Paper : Ink, FontFamily = Text, FontSize = 15, FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(18, 9, 18, 10), Margin = new Thickness(0, 0, 10, 8), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left };
            b.Tag = text;
            b.Click += (s, e) => action();
            return b;
        }

        static ControlTemplate Shape(Brush fill, Brush edge)
        {
            var t = new ControlTemplate(typeof(Button));
            var outer = new FrameworkElementFactory(typeof(Border), "focus");
            outer.SetValue(Border.BorderThicknessProperty, new Thickness(2));
            outer.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
            outer.SetValue(Border.PaddingProperty, new Thickness(2));
            var body = new FrameworkElementFactory(typeof(Border), "body");
            body.SetValue(Border.BackgroundProperty, fill);
            body.SetValue(Border.BorderBrushProperty, edge);
            body.SetValue(Border.BorderThicknessProperty, new Thickness(1.5));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            body.AppendChild(content);
            outer.AppendChild(body);
            t.VisualTree = outer;
            Action<DependencyProperty, string, DependencyProperty, object> when = (p, name, what, value) =>
            {
                var trigger = new Trigger { Property = p, Value = p != UIElement.IsEnabledProperty };
                trigger.Setters.Add(name == null ? new Setter(what, value) : new Setter(what, value, name));
                t.Triggers.Add(trigger);
            };
            when(UIElement.IsMouseOverProperty, "body", UIElement.OpacityProperty, 0.78);
            when(System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, "body", UIElement.OpacityProperty, 0.6);
            when(UIElement.IsKeyboardFocusedProperty, "focus", Border.BorderBrushProperty, Ink);
            when(UIElement.IsEnabledProperty, null, UIElement.OpacityProperty, 0.4);
            return t;
        }

        public void SaveTo(string file)
        {
            const double scale = 1.5;
            showModes = file.Contains("modes");
            Draw();
            Content = null;
            var page = new Border { Background = Paper, Child = root, Width = Width, Height = Height };
            System.Windows.Documents.TextElement.SetFontFamily(page, Text);
            TextOptions.SetTextFormattingMode(page, TextFormattingMode.Ideal);
            for (int i = 0; i < 3; i++)
            {
                page.Measure(new Size(Width, Height));
                page.Arrange(new Rect(0, 0, Width, Height));
                page.UpdateLayout();
                if (showModes) below.ScrollToBottom();
                Dispatcher.Invoke(new Action(() => { }), DispatcherPriority.ContextIdle);
            }
            var picture = new RenderTargetBitmap((int)(Width * scale), (int)(Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            picture.Render(page);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(picture));
            using (var f = File.Create(file)) png.Save(f);
        }
    }

    /// <summary>A ball that crosses the screen in a tenth of a second: each picture the monitor shows of it.</summary>
    class Strip : FrameworkElement
    {
        readonly double now, best;
        readonly Brush ink;

        public Strip(double now, double best, Brush ink)
        {
            this.now = now; this.best = best; this.ink = ink;
            AutomationProperties.SetName(this, string.Format("A tenth of a second has {0:0} pictures now{1}", now / 10, best > 0 ? string.Format(" and could have {0:0}", best / 10) : ""));
        }

        protected override Size MeasureOverride(Size available) { return new Size(0, best > 0 ? 92 : 46); }

        protected override void OnRender(DrawingContext dc)
        {
            Row(dc, 0, now, true);
            if (best > 0) Row(dc, 46, best, false);
        }

        void Row(DrawingContext dc, double y, double hz, bool full)
        {
            const double r = 11, text = 190;
            double wide = ActualWidth - text - 2 * r;
            int count = Math.Max(1, (int)Math.Round(hz / 10));
            var pen = new Pen(ink, 1.6);
            for (int i = 0; i < count; i++)
                dc.DrawEllipse(full ? ink : null, pen, new Point(r + 1 + wide * i / Math.Max(1, count - 1), y + r + 4), r, r);
            var label = new FormattedText(string.Format("{0} in 1/10 second", count), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 14, ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(label, new Point(ActualWidth - label.Width, y + r + 4 - label.Height / 2));
        }
    }

    /// <summary>Invented monitors, to look at the program without the problem: --demo stuck, cable, input or fine.</summary>
    static class Demo
    {
        static Mode M(int w, int h, double hz, double clock) { return new Mode { Width = w, Height = h, Hz = hz, PixelClock = clock }; }

        public static List<Display> Make(string kind)
        {
            var full = new[] { M(2560, 1440, 165, 645), M(2560, 1440, 144, 586.6), M(2560, 1440, 120, 497.75), M(2560, 1440, 60, 241.5), M(1920, 1080, 120, 297), M(1920, 1080, 60, 148.5), M(1280, 720, 60, 74.25) };
            var d = new Display { Device = "demo1", Name = "Gaming 27", Plug = kind == "stuck" || kind == "fine" ? Plug.DisplayPort : Plug.Hdmi, Width = 2560, Height = 1440, Hz = kind == "fine" ? 165 : 59.95 };
            d.Edid = new Edid { Name = "Gaming 27", MaxHz = 165 };
            d.Edid.Modes.AddRange(kind == "input" ? full.Skip(3) : full);
            d.Offered.AddRange(kind == "stuck" || kind == "fine" ? full : full.Skip(3));
            var office = new Display { Device = "demo2", Name = "Office 24", Plug = Plug.Hdmi, Width = 1920, Height = 1080, Hz = 60, Edid = new Edid { Name = "Office 24", MaxHz = 75 } };
            office.Edid.Modes.Add(full[5]);
            office.Offered.Add(full[5]);
            return new List<Display> { d, office };
        }
    }
}
