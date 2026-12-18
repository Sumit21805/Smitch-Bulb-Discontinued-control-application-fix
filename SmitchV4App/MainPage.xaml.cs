using System.Globalization;
using System.Net.Sockets;
using System.Text;
using Microsoft.Maui.Controls.Shapes;
#if ANDROID
using Android.Content;
using Android.Provider;
#endif

namespace SmitchV4App;

public partial class MainPage : ContentPage
{
    const string BulbIp = "192.168.4.1";
    const int BulbPort = 80;
    static readonly Color Bg = Color.FromArgb("#0A0C12");
    static readonly Color CardBg = Color.FromArgb("#D1121622");
    static readonly Color Line = Color.FromArgb("#26FFFFFF");
    static readonly Color TextMain = Color.FromArgb("#F8FAFC");
    static readonly Color TextMuted = Color.FromArgb("#64748B");
    static readonly Color Accent = Color.FromArgb("#6366F1");

    readonly Label _status = new() { Text = "Checking…", TextColor = TextMuted, FontSize = 11, VerticalTextAlignment = TextAlignment.Center, HorizontalTextAlignment = TextAlignment.End };
    readonly Label _result = new() { Text = "Connect to Smitch_v152, then refresh.", TextColor = Color.FromArgb("#94A3B8"), FontSize = 12 };
    readonly VerticalStackLayout _content = new() { Spacing = 14 };
    Button? _rgbTab, _whiteTab;
    View? _rgbPanel, _whitePanel;
    Label? _hexLabel, _hueLabel, _kelvinLabel;
    Border? _swatch;
    Slider? _brightnessSlider;
    Label? _brightnessValue;
    TemperatureDialDrawable? _tempDrawable;
    ColorWheelDrawable? _wheelDrawable;
    GraphicsView? _wheelView;
    AmbientGlowDrawable? _ambientDrawable;
    GraphicsView? _ambientView;
    Button? _powerButton;
    double _hue = 220, _sat = 1, _kelvin = 4000;
    int _brightness = 80;
    string _hex = "#000080";
    string _power = "UNKNOWN";
    bool _busy;

    public MainPage()
    {
        InitializeComponent();
        Resources.Add(new Style(typeof(Label)) { Setters = { new Setter { Property = Label.FontFamilyProperty, Value = "PlusJakarta" } } });
        Resources.Add(new Style(typeof(Button)) { Setters = { new Setter { Property = Button.FontFamilyProperty, Value = "PlusJakarta" } } });
        BuildUi();
        _ = RefreshConnection();
    }

    void BuildUi()
    {
        _ambientDrawable = new AmbientGlowDrawable();
        var ambient = new GraphicsView { Drawable = _ambientDrawable, InputTransparent = true };
        _ambientView=ambient;
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing=7, Padding = new Thickness(14, 5, 14, 7) };
        var brand = new HorizontalStackLayout { Spacing = 10, VerticalOptions = LayoutOptions.Center, Children =
        {
            new Border { WidthRequest=38, HeightRequest=38, Stroke=Line, StrokeShape=new RoundRectangle{CornerRadius=12}, Background=Color.FromArgb("#18FFFFFF"), Content=new Label{Text="✦",FontSize=21,TextColor=Colors.White,HorizontalTextAlignment=TextAlignment.Center,VerticalTextAlignment=TextAlignment.Center} },
            new VerticalStackLayout { Spacing=0, VerticalOptions=LayoutOptions.Center, Children={
                new Label { Text = "LUMA", FontSize = 19, CharacterSpacing = 1.5, FontAttributes = FontAttributes.Bold, TextColor = Colors.White },
                new Label { Text = "Smitch SB-161001", FontSize = 10, TextColor = TextMuted }
            }}
        } };
        header.Add(brand);
        var status = new Border { Padding = new Thickness(10, 7), Stroke = Line, StrokeShape = new RoundRectangle { CornerRadius = 18 }, Background = CardBg, Content = _status };
        var statusTap = new TapGestureRecognizer(); statusTap.Tapped += (_, _) => OpenWifiSettings(); status.GestureRecognizers.Add(statusTap);
        var settings = new Button { Text="⚙",FontSize=19,WidthRequest=40,HeightRequest=40,Padding=0,CornerRadius=12,BackgroundColor=Color.FromArgb("#0DFFFFFF"),TextColor=Color.FromArgb("#94A3B8"),BorderColor=Line,BorderWidth=1 };
        settings.Clicked += (_,_)=>OpenWifiSettings();
        header.Add(status, 1); header.Add(settings, 2);

        var modePillGrid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 2 };
        _rgbTab = ModeButton("●  RGB Colour", true, () => SwitchMode(false));
        _whiteTab = ModeButton("◐  Pure White", false, () => SwitchMode(true));
        modePillGrid.Add(_rgbTab, 0); modePillGrid.Add(_whiteTab, 1);
        var modePill = new Border { Padding=4, Stroke=Line, StrokeShape=new RoundRectangle{CornerRadius=28}, Background=Color.FromArgb("#59000000"), HorizontalOptions=LayoutOptions.Center, Content=modePillGrid };

        var controlStack = new VerticalStackLayout { Spacing = 12 };
        _rgbPanel = BuildRgbPanel();
        _whitePanel = BuildWhitePanel();
        controlStack.Children.Add(_rgbPanel);
        controlStack.Children.Add(_whitePanel);
        _whitePanel.IsVisible = false;

        var quickColors = new Grid { ColumnDefinitions={new ColumnDefinition(GridLength.Star),new ColumnDefinition(GridLength.Star)},RowDefinitions={new RowDefinition(GridLength.Auto),new RowDefinition(GridLength.Auto)},ColumnSpacing=6,RowSpacing=4 };
        var quickIndex=0;
        foreach (var (name, color) in new[] { ("Red", "#FF0000"), ("Blue", "#0000FF"), ("Green", "#00FF00"), ("White", "#FFFFFF") })
        {
            var chip=PreviewChip(name, color, () => { SwitchMode(false); SetColor(color); _ = SendColor(color); });
            quickColors.Add(chip,quickIndex%2,quickIndex/2); quickIndex++;
        }

        _brightnessSlider = new Slider { Minimum = 1, Maximum = 100, Value = _brightness, MinimumTrackColor = Accent, MaximumTrackColor = Line, ThumbColor = Colors.White };
        _brightnessValue = new Label { Text = $"{_brightness}%", TextColor = TextMain, FontSize = 13, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.End };
        _brightnessSlider.ValueChanged += (_, e) => { _brightness = (int)Math.Round(e.NewValue); _brightnessValue.Text = $"{_brightness}%"; };
        _brightnessSlider.DragCompleted += (_, _) => _ = ApplyBrightness();
        var brightHeading = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, Children =
        {
            new Label { Text = "BRIGHTNESS", TextColor = TextMuted, FontSize = 10, CharacterSpacing = 1.2, VerticalTextAlignment = TextAlignment.Center }, _brightnessValue
        } };
        var levels = new Grid { ColumnSpacing = 6 };
        for (var i = 0; i < 5; i++) levels.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        foreach (var (value, col) in new[] { (10, 0), (25, 1), (50, 2), (75, 3), (100, 4) })
            levels.Add(Chip($"{value}%", () => { _brightness = value; _brightnessSlider.Value = value; _ = ApplyBrightness(); }), col);
        var brightnessBody = new VerticalStackLayout { Spacing = 8, Children = { brightHeading, _brightnessSlider, levels } };

        _powerButton = ActionButton("⏻  Set bulb ON", () => _ = TogglePower(), true);
        _powerButton.FontSize = 14; _powerButton.Padding = new Thickness(15, 14);
        _powerButton.BackgroundColor = Color.FromArgb("#2110B981"); _powerButton.TextColor = Color.FromArgb("#10B981"); _powerButton.BorderColor = Color.FromArgb("#6610B981");

        var feedback = new VerticalStackLayout { Spacing = 6, Children = { _result, ActionButton("↻  REFRESH CONNECTION", () => _ = RefreshConnection()) } };
        var content = new VerticalStackLayout { Spacing = 12, Children =
        {
            Card("COLOR STUDIO", controlStack),
            new VerticalStackLayout { Spacing = 7, Children = { SectionLabel("QUICK PICKS"), quickColors } },
            Card("LIGHT LEVEL", brightnessBody),
            _powerButton,
            Card("LOCAL CONNECTION", feedback),
            Card("DEVICE", new VerticalStackLayout { Spacing = 5, Children =
            {
                Info("Model", "Smitch SB-161001 · B22 RGB+CCT"), Info("Wi-Fi", "Smitch_v152"), Info("Address", $"{BulbIp}:{BulbPort}")
            } }),
            Card("DEVELOPER TOOLS", new VerticalStackLayout { Spacing = 8, Children =
            {
                new Label { Text = "Recovery commands from the original app protocol.", TextColor = TextMuted, FontSize = 12 },
                ActionButton("RUN MODEL RECOVERY", () => _ = ConfirmAndSend("0000xx05SMTH", "Run model recovery once? The bulb may disconnect briefly.")),
                ActionButton("SEND FIRMWARE FOLLOW-UP", () => _ = ConfirmAndSend("0000xx03", "Send the firmware follow-up once? The bulb may disconnect briefly."))
            } })
        } };

        var controller = new VerticalStackLayout { Spacing = 11, Padding = new Thickness(13), Children =
        {
            modePill,
            Card("",controlStack),
            new VerticalStackLayout { Spacing=8, Children={SectionLabel("QUICK COLORS"),quickColors, Card("",brightnessBody), _powerButton} },
            Card("", new VerticalStackLayout { Spacing=9, Children={feedback} }),
            content.Children[5], content.Children[6],
            new Label { Text="Smitch SB-161001  ·  local Wi-Fi control",TextColor=TextMuted,FontSize=10,HorizontalTextAlignment=TextAlignment.Center,Margin=new Thickness(0,3,0,4) }
        } };
        var scroll = new ScrollView { Content=controller, VerticalScrollBarVisibility=ScrollBarVisibility.Always, Padding=new Thickness(0,0,0,14) };
        var root = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) }, BackgroundColor = Bg };
        root.Add(ambient, 0, 0); Grid.SetRowSpan(ambient, 2); Grid.SetColumnSpan(ambient, 1);
        root.Add(header, 0, 0);
        root.Add(scroll, 0, 1);
        AppRoot.Add(root);
    }

    View BuildRgbPanel()
    {
        _wheelDrawable = new ColorWheelDrawable { Hue = _hue, Saturation = _sat };
        var wheel = new GraphicsView { HeightRequest = 280, WidthRequest = 280, HorizontalOptions = LayoutOptions.Center, Drawable = _wheelDrawable };
        _wheelView = wheel;
        wheel.StartInteraction += (_, e) => SelectWheelColor(wheel, e.Touches[0]);
        wheel.DragInteraction += (_, e) => { if (e.Touches.Length > 0) SelectWheelColor(wheel, e.Touches[0]); };
        wheel.EndInteraction += (_, _) => _ = SendColor(_hex);
        _swatch = new Border { WidthRequest = 22, HeightRequest = 22, Stroke = Colors.White.WithAlpha(.4f), StrokeThickness = 2, StrokeShape = new Ellipse(), Background = Color.FromArgb(_hex), VerticalOptions = LayoutOptions.Center };
        _hexLabel = new Label { Text = _hex, TextColor = TextMain, FontSize = 14, FontAttributes = FontAttributes.Bold };
        _hueLabel = new Label { Text = "H: 220°  ·  S: 100%", TextColor = TextMuted, FontSize = 10 };
        var preview = new Border { Margin = new Thickness(0,4,0,0), Padding = new Thickness(15,8), Stroke = Line, StrokeShape = new RoundRectangle { CornerRadius=22 }, Background=Color.FromArgb("#59000000"), HorizontalOptions=LayoutOptions.Center,
            Content = new HorizontalStackLayout { Spacing=10, Children={_swatch,new VerticalStackLayout{Spacing=0,VerticalOptions=LayoutOptions.Center,Children={_hexLabel,_hueLabel}}} } };
        return new VerticalStackLayout { Spacing = 6, Children = { wheel, preview } };
    }

    View BuildWhitePanel()
    {
        _tempDrawable = new TemperatureDialDrawable();
        var dial = new GraphicsView { HeightRequest = 270, WidthRequest = 280, HorizontalOptions = LayoutOptions.Center, Drawable = _tempDrawable };
        dial.StartInteraction += (_, e) => SelectKelvin(dial, e.Touches[0]);
        dial.DragInteraction += (_, e) => { if (e.Touches.Length > 0) SelectKelvin(dial, e.Touches[0]); };
        dial.EndInteraction += (_, _) => _ = Send($"0001xx10{(int)_kelvin}");
        _kelvinLabel = new Label { Text = "4000 K · Neutral White", TextColor = TextMain, FontSize = 15, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center };
        var presets = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 6 };
        foreach (var (name, kelvin, color, col) in new[] { ("WARM", 2700, "#FFA734", 0), ("NEUTRAL", 4000, "#FFF4E5", 1), ("COOL", 6500, "#CEE4FF", 2) })
            presets.Add(PreviewChip(name, color, () => { _kelvin = kelvin; UpdateKelvin(); if (_tempDrawable is not null) { _tempDrawable.Kelvin = kelvin; dial.Invalidate(); } _ = Send($"0001xx10{kelvin}"); }, compact:true), col);
        return new VerticalStackLayout { Spacing = 8, Children = { dial, _kelvinLabel, presets } };
    }

    void SelectWheelColor(GraphicsView wheel, PointF point)
    {
        var size = Math.Min((float)wheel.Width, (float)wheel.Height);
        var dx = point.X - size / 2; var dy = point.Y - size / 2;
        _sat = Math.Clamp(Math.Sqrt(dx * dx + dy * dy) / (size * .46), 0, 1);
        _hue = (Math.Atan2(dx, -dy) * 180 / Math.PI + 360) % 360;
        UpdateRgbPreview();
        if (_wheelDrawable is not null) { _wheelDrawable.Hue = _hue; _wheelDrawable.Saturation = _sat; wheel.Invalidate(); }
    }
    void SelectKelvin(GraphicsView dial, PointF point)
    {
        var size = Math.Min((float)dial.Width, (float)dial.Height);
        double angle = Math.Atan2(point.Y - size / 2, point.X - size / 2) * 180 / Math.PI;
        if (angle < 0) angle += 360;

        // The painted sweep runs 135° -> 405° (lower-left, around the top, to lower-right).
        // The unpainted 90° bottom gap selects its nearest endpoint instead of introducing
        // V3's abrupt threshold jump while the finger is moving over the active arc.
        double unwrapped = angle >= 135 ? angle : angle <= 45 ? angle + 360 : angle <= 90 ? 405 : 135;
        var progress = Math.Clamp((unwrapped - 135) / 270, 0, 1);
        _kelvin = Math.Clamp(Math.Round((2700 + progress * (6500 - 2700)) / 50) * 50, 2700, 6500);
        UpdateKelvin();
        if (_tempDrawable is not null) { _tempDrawable.Kelvin = (int)_kelvin; dial.Invalidate(); }
    }

    Button ModeButton(string title, bool selected, Action action)
    {
        var button = new Button { Text = title, FontSize = 11, CharacterSpacing = .1, FontAttributes = FontAttributes.None, CornerRadius = 24, Padding = new Thickness(12, 9), BackgroundColor = selected ? Color.FromArgb("#26FFFFFF") : Colors.Transparent, TextColor = selected ? Colors.White : TextMuted, BorderColor = selected ? Color.FromArgb("#1FFFFFFF") : Colors.Transparent, BorderWidth = 1 };
        button.Clicked += (_, _) => action(); return button;
    }
    void SwitchMode(bool white)
    {
        if (_rgbPanel is null || _whitePanel is null || _rgbTab is null || _whiteTab is null) return;
        _rgbPanel.IsVisible = !white; _whitePanel.IsVisible = white;
        _rgbTab.BackgroundColor = white ? Colors.Transparent : Color.FromArgb("#26FFFFFF"); _rgbTab.TextColor = white ? TextMuted : Colors.White; _rgbTab.BorderColor=white?Colors.Transparent:Color.FromArgb("#1FFFFFFF");
        _whiteTab.BackgroundColor = white ? Color.FromArgb("#26FFFFFF") : Colors.Transparent; _whiteTab.TextColor = white ? Colors.White : TextMuted; _whiteTab.BorderColor=white?Color.FromArgb("#1FFFFFFF"):Colors.Transparent;
    }
    Border Card(string title, View content)
    {
        var body = new VerticalStackLayout { Spacing = 11 };
        if (!string.IsNullOrWhiteSpace(title)) body.Children.Add(SectionLabel(title));
        body.Children.Add(content);
        return new Border { Padding = 16, StrokeShape = new RoundRectangle { CornerRadius = 20 }, Background = CardBg, Stroke = Line, Content = body };
    }
    Label SectionLabel(string text) => new() { Text = text, TextColor = TextMuted, FontSize = 10, CharacterSpacing = 1.3, FontAttributes = FontAttributes.Bold };
    Label Info(string name, string value) => new() { Text = $"{name}   {value}", TextColor = Color.FromArgb("#CCD4E8"), FontSize = 12 };
    Button ActionButton(string text, Action action, bool primary = false) { var b = new Button { Text = text, FontSize = 12, CornerRadius = 15, Padding = new Thickness(12, 12), BackgroundColor = primary ? Accent : Color.FromArgb("#202A3E"), TextColor = primary ? Bg : TextMain, BorderColor = primary ? Accent : Line, BorderWidth = 1, FontAttributes = FontAttributes.Bold }; b.Clicked += (_, _) => action(); return b; }
    Button Chip(string text, Action action) { var b = new Button { Text = text, FontSize = 9, CharacterSpacing = .3, CornerRadius = 14, Padding = new Thickness(10, 9), BackgroundColor = Color.FromArgb("#202A3E"), TextColor = TextMain, BorderColor = Line, BorderWidth = 1 }; b.Clicked += (_, _) => action(); return b; }
    Border PreviewChip(string text, string color, Action action, bool compact=false)
    {
        var dotSize=compact?12:16;
        var dot=new Border { WidthRequest=dotSize,HeightRequest=dotSize,Background=Color.FromArgb(color),Stroke=Color.FromArgb("#77FFFFFF"),StrokeThickness=1,StrokeShape=new Ellipse(),VerticalOptions=LayoutOptions.Center };
        var label=new Label { Text=text,TextColor=TextMain,FontSize=compact?8:11,HorizontalTextAlignment=TextAlignment.Center,VerticalTextAlignment=TextAlignment.Center,LineBreakMode=LineBreakMode.NoWrap };
        var inner=new Grid { ColumnDefinitions={new ColumnDefinition(GridLength.Star),new ColumnDefinition(GridLength.Auto)},ColumnSpacing=compact?4:9,Padding=new Thickness(compact?6:12,compact?8:10) };
        inner.Add(label,0); inner.Add(dot,1);
        var card=new Border { HeightRequest=compact?40:48,Background=Color.FromArgb("#202A3E"),Stroke=Line,StrokeShape=new RoundRectangle{CornerRadius=14},Content=inner };
        SemanticProperties.SetDescription(card,$"{text} color preset");
        var tap=new TapGestureRecognizer();tap.Tapped+=(_,_)=>action();card.GestureRecognizers.Add(tap);
        return card;
    }

    void SetColor(string hex)
    {
        _hex = hex;
        var (h, s) = RgbToHsv(Convert.ToInt32(hex.Substring(1, 2), 16), Convert.ToInt32(hex.Substring(3, 2), 16), Convert.ToInt32(hex.Substring(5, 2), 16));
        _hue = h; _sat = s; UpdateRgbPreview();
        if (_wheelDrawable is not null) { _wheelDrawable.Hue = _hue; _wheelDrawable.Saturation = _sat; _wheelView?.Invalidate(); }
    }
    void UpdateRgbPreview()
    {
        var (r, g, b) = HsvToRgb(_hue, _sat); _hex = $"#{r:X2}{g:X2}{b:X2}";
        if (_hexLabel is not null) _hexLabel.Text = _hex;
        if (_hueLabel is not null) _hueLabel.Text = $"HUE {(int)_hue}°  ·  SATURATION {(int)(_sat * 100)}%";
        if (_swatch is not null) _swatch.Background = Color.FromArgb(_hex);
        if (_wheelDrawable is not null) { _wheelDrawable.Hue=_hue; _wheelDrawable.Saturation=_sat; _wheelView?.Invalidate(); }
        if (_ambientDrawable is not null) { _ambientDrawable.GlowColor = Color.FromArgb(_hex); _ambientView?.Invalidate(); }
    }
    void UpdateKelvin() { if (_kelvinLabel is not null) _kelvinLabel.Text = $"{(int)_kelvin} K · {(_kelvin < 3300 ? "Warm White" : _kelvin < 4800 ? "Neutral White" : "Cool White")}"; if (_ambientDrawable is not null) { var f=Math.Clamp((6500-_kelvin)/3800,0,1); _ambientDrawable.GlowColor=Color.FromRgb((int)(206+49*f),(int)(228-61*f),(int)(255-203*f)); _ambientView?.Invalidate(); } }
    static (int r, int g, int b) HsvToRgb(double h, double s)
    {
        var c = s; var x = c * (1 - Math.Abs((h / 60 % 2) - 1)); var m = 1 - c;
        (double r, double g, double b) t = h switch { < 60 => (c, x, 0), < 120 => (x, c, 0), < 180 => (0, c, x), < 240 => (0, x, c), < 300 => (x, 0, c), _ => (c, 0, x) };
        return ((int)((t.r + m) * 255), (int)((t.g + m) * 255), (int)((t.b + m) * 255));
    }
    static (double h, double s) RgbToHsv(int ri, int gi, int bi)
    {
        double r = ri / 255d, g = gi / 255d, b = bi / 255d, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        double h = d == 0 ? 0 : max == r ? 60 * (((g - b) / d) % 6) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
        return ((h + 360) % 360, max == 0 ? 0 : d / max);
    }
    async Task SendColor(string hex)
    {
        SetColor(hex);
        var (r, g, b) = HsvToRgb(_hue, _sat);
        foreach (var effectOff in new[] { "0001xx050", "0001xx060", "0001xx040" }) await Send(effectOff);
        await Send("0001xx01" + string.Concat(new[] { r, g, b }.Select(x => x.ToString("000", CultureInfo.InvariantCulture))));
    }
    async Task ConfirmAndSend(string command, string prompt) { if (await DisplayAlertAsync("Confirm bulb command", prompt, "Send", "Cancel")) await Send(command); }
    async Task Send(string cmd)
    {
        if (_busy) { _result.Text = "One command is still sending. Try again in a moment."; return; }
        _busy = true;
        try { using var client = new TcpClient(); using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4)); await client.ConnectAsync(BulbIp, BulbPort, timeout.Token); await using var stream = client.GetStream(); var bytes = Encoding.ASCII.GetBytes(cmd + "\r"); await stream.WriteAsync(bytes, timeout.Token); await stream.FlushAsync(timeout.Token); _result.Text = $"Sent locally · {cmd} · bulb state is not confirmed"; }
        catch (Exception ex) { _result.Text = $"Could not send: {ex.Message}"; }
        finally { _busy = false; }
    }
    async Task TogglePower()
    {
        var next = _power == "ON" ? "OFF" : "ON";
        await Send(next == "ON" ? "0001xx09xxx1" : "0001xx09xxx0");
        _power = next;
        if (_powerButton is not null)
        {
            _powerButton.Text = next == "ON" ? "⏻  Bulb is ON · unconfirmed" : "⏻  Bulb is OFF · unconfirmed";
            _powerButton.TextColor = next == "ON" ? Color.FromArgb("#10B981") : Color.FromArgb("#EF4444");
            _powerButton.BackgroundColor = next == "ON" ? Color.FromArgb("#2110B981") : Color.FromArgb("#21EF4444");
        }
    }
    Task ApplyBrightness() => Send($"0001xx07{Math.Clamp(_brightness, 5, 100):000}");
    async Task RefreshConnection()
    {
        _status.Text = "Checking…";
        try { using var client = new TcpClient(); using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2)); await client.ConnectAsync(BulbIp, BulbPort, timeout.Token); _status.Text = "●  BULB ONLINE"; _result.Text = "Local Wi-Fi link found. Connection check sends no bulb command."; }
        catch { _status.Text = "●  OFFLINE"; _result.Text = "Join Smitch_v152 in Wi-Fi settings (stay connected without internet), then refresh."; }
    }
    void OpenWifiSettings()
    {
#if ANDROID
        var intent = new Intent(Settings.ActionWifiSettings);
        intent.AddFlags(ActivityFlags.NewTask);
        Android.App.Application.Context.StartActivity(intent);
#else
        _ = Launcher.Default.OpenAsync("ms-settings:network-wifi");
#endif
    }

    sealed class AmbientGlowDrawable : IDrawable
    {
        public Color GlowColor { get; set; } = Color.FromArgb("#40FF0055");
        public void Draw(ICanvas canvas, RectF bounds)
        {
            var cx=bounds.Center.X; var cy=Math.Min(bounds.Height*.42f,300); var max=Math.Max(bounds.Width,bounds.Height)*.72f;
            for(var i=28;i>=1;i--)
            {
                var t=i/28f; var alpha=(int)(Math.Pow(1-t,2)*34);
                if(alpha<1) continue;
                canvas.FillColor=Color.FromRgba(GlowColor.Red,GlowColor.Green,GlowColor.Blue,alpha/255f);
                canvas.FillCircle(cx,cy,max*t);
            }
        }
    }

    sealed class ColorWheelDrawable : IDrawable
    {
        public double Hue { get; set; } = 220;
        public double Saturation { get; set; } = 1;
        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            float size = Math.Min(dirtyRect.Width, dirtyRect.Height), radius = size * .46f, cx = dirtyRect.Center.X, cy = dirtyRect.Center.Y;
            const int hueSteps = 180, satSteps = 24, arcSteps = 3;
            for (var ring = 0; ring < satSteps; ring++)
            {
                float innerRadius = radius * ring / satSteps;
                float outerRadius = radius * (ring + 1) / satSteps;
                float sat = (ring + .5f) / satSteps;
                for (var i = 0; i < hueSteps; i++)
                {
                    float hue = (i + .5f) * 360f / hueSteps;
                    float angle0 = i * 2 * MathF.PI / hueSteps - MathF.PI / 2;
                    float angle1 = (i + 1.04f) * 2 * MathF.PI / hueSteps - MathF.PI / 2;
                    var path = new PathF();
                    if (ring == 0) path.MoveTo(cx, cy);
                    else path.MoveTo(cx + innerRadius * MathF.Cos(angle0), cy + innerRadius * MathF.Sin(angle0));
                    for (var segment = 0; segment <= arcSteps; segment++)
                    {
                        float a = angle0 + (angle1 - angle0) * segment / arcSteps;
                        path.LineTo(cx + outerRadius * MathF.Cos(a), cy + outerRadius * MathF.Sin(a));
                    }
                    for (var segment = arcSteps; segment >= 0 && ring > 0; segment--)
                    {
                        float a = angle0 + (angle1 - angle0) * segment / arcSteps;
                        path.LineTo(cx + innerRadius * MathF.Cos(a), cy + innerRadius * MathF.Sin(a));
                    }
                    path.Close();
                    var (r, g, b) = HsvToRgb(hue, sat); canvas.FillColor = Color.FromRgb(r, g, b); canvas.FillPath(path);
                }
            }
            canvas.StrokeColor = Color.FromArgb("#55FFFFFF"); canvas.StrokeSize = 1; canvas.DrawCircle(cx, cy, radius);
            // Match V3: red starts at 12 o'clock and hue increases clockwise; saturation grows outwards from white.
            double markerAngle = (Hue - 90) * Math.PI / 180;
            float markerRadius = radius * (float)Saturation;
            float mx = cx + markerRadius * (float)Math.Cos(markerAngle), my = cy + markerRadius * (float)Math.Sin(markerAngle);
            canvas.FillColor = Color.FromArgb("#88000000"); canvas.FillCircle(mx, my, size * .055f);
            var (mr, mg, mb) = HsvToRgb(Hue, Saturation); canvas.FillColor = Color.FromRgb(mr, mg, mb); canvas.FillCircle(mx, my, size * .043f);
            canvas.StrokeColor = Colors.White; canvas.StrokeSize = 3; canvas.DrawCircle(mx, my, size * .043f);
        }
    }
    sealed class TemperatureDialDrawable : IDrawable
    {
        public int Kelvin { get; set; } = 4000;
        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            float size = Math.Min(dirtyRect.Width, dirtyRect.Height), radius = size * .39f, cx = dirtyRect.Center.X, cy = dirtyRect.Center.Y;
            // Draw the track and color segments from the same Cartesian angle convention
            // used by SelectKelvin: 0° is right, 90° is bottom, angles increase clockwise.
            const int trackSteps = 120;
            canvas.StrokeColor = Color.FromArgb("#22FFFFFF"); canvas.StrokeSize = size * .065f;
            for (var i = 0; i < trackSteps; i++)
            {
                float a0 = (135 + i * 270f / trackSteps) * MathF.PI / 180;
                float a1 = (135 + (i + 1) * 270f / trackSteps) * MathF.PI / 180;
                canvas.DrawLine(cx + radius * MathF.Cos(a0), cy + radius * MathF.Sin(a0), cx + radius * MathF.Cos(a1), cy + radius * MathF.Sin(a1));
            }
            const int steps = 60;
            for (int i = 0; i < steps; i++)
            {
                float p = i / (float)(steps - 1), angle = 135 + (i / (float)steps) * 270, end = 135 + ((i + 1.2f) / steps) * 270;
                int k = (int)(2700 + p * 3800);
                var col = KelvinColor(k);
                float a0 = angle * MathF.PI / 180, a1 = end * MathF.PI / 180;
                canvas.StrokeColor = col; canvas.StrokeSize = size * .048f;
                canvas.DrawLine(cx + radius * MathF.Cos(a0), cy + radius * MathF.Sin(a0), cx + radius * MathF.Cos(a1), cy + radius * MathF.Sin(a1));
            }
            canvas.FillColor = CardBg; canvas.FillCircle(cx, cy, radius * .67f);
            canvas.FontColor = TextMain; canvas.FontSize = size * .12f; canvas.DrawString($"{Kelvin} K", cx-radius*.65f,cy-size*.16f,radius*1.3f,size*.2f,HorizontalAlignment.Center,VerticalAlignment.Center);
            var label = Kelvin < 3300 ? "WARM WHITE" : Kelvin < 4800 ? "NEUTRAL WHITE" : "COOL WHITE";
            canvas.FontColor = Color.FromArgb("#94A3B8"); canvas.FontSize = size * .047f; canvas.DrawString(label,cx-radius*.65f,cy+size*.015f,radius*1.3f,size*.12f,HorizontalAlignment.Center,VerticalAlignment.Center);

            float progress = Math.Clamp((Kelvin - 2700) / 3800f, 0, 1);
            float knobAngle = (135 + progress * 270) * MathF.PI / 180;
            float kx = cx + radius * MathF.Cos(knobAngle), ky = cy + radius * MathF.Sin(knobAngle);
            canvas.FillColor = Color.FromArgb("#99000000"); canvas.FillCircle(kx, ky, size * .061f);
            canvas.FillColor = Colors.White; canvas.FillCircle(kx, ky, size * .052f);
            canvas.StrokeColor = Color.FromArgb("#FF191C25"); canvas.StrokeSize = 2; canvas.DrawCircle(kx, ky, size * .052f);
        }

        static Color KelvinColor(int k) => k <= 2700 ? Color.FromArgb("#FFA734")
            : k <= 3000 ? Color.FromArgb("#FFB74D")
            : k <= 3500 ? Color.FromArgb("#FFCC80")
            : k <= 4000 ? Color.FromArgb("#FFF3E0")
            : k <= 4800 ? Colors.White
            : k <= 5600 ? Color.FromArgb("#EBF4FF")
            : Color.FromArgb("#CEE4FF");
    }
}
