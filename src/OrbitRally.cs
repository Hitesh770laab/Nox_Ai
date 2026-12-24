using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Nox
{
    // The component owns its match. No dispatcher or rendering callbacks survive a pause.
    internal sealed class OrbitRally : Grid
    {
        const double W = 414, H = 332, Wall = 8, Radius = 7, TopY = 26, BottomY = H - TopY;
        const double HalfPlayer = 43, HalfBot = 37, HalfHeight = 5, Hit = HalfHeight + Radius;
        const int Goal = 5;
        static readonly Brush Mint = Solid("#66E5D6"), Lilac = Solid("#B6A0FF"), Ink = Solid("#0D2025"),
            Surface = Solid("#1B202B"), White = Solid("#F3F6FF"), Muted = Solid("#99A5BD"),
            Selected = Solid("#31394C"), Clear = Brushes.Transparent;
        enum Phase { Ready, Playing, Paused, End }
        Phase phase;
        bool active = true, expert, left, right, mouse;
        int playerScore, botScore;
        public event Action<bool> MatchFinished;
        double player, bot, x, y, vx, vy, speed, mouseX, aim, reaction, serveDelay;
        double burstAge, burstX, burstY, trailDelay;
        bool playerPoint;
        readonly Random random = new Random();
        readonly Stopwatch clock = new Stopwatch();
        readonly Point[] trail = new Point[13];
        readonly TextBlock you, nox, hint, result, point;
        readonly Button start, topAction, casual, hard;
        readonly Border pauseShade;
        readonly Rink rink;
        Brush burstColor;

        public OrbitRally()
        {
            Focusable = true;
            FocusVisualStyle = null;
            FontFamily font = new FontFamily("Segoe UI");
            var root = new Canvas { Width = W, Height = 434 };
            root.SetValue(TextElement.FontFamilyProperty, font);
            Children.Add(new Viewbox { Stretch = Stretch.Uniform, Child = root });
            Put(root, Label("You", 15, Mint), 4, 0, 50, 40);
            Put(root, you = Label("0", 24, White), 54, 0, 34, 40);
            Put(root, nox = Label("0", 24, White), W - 88, 0, 34, 40);
            Put(root, Label("Nox", 15, Lilac), W - 54, 0, 50, 40);
            Put(root, hint = Label("First to " + Goal, 13, Muted), W/2 - 60, 0, 120, 40);
            Put(root, topAction = ActionButton("Pause", 13, Surface, White), W/2 - 47, 3, 94, 34);
            topAction.Click += delegate {
                if (phase == Phase.Playing) Pause(); else Reset();
                Focus();
            };

            var board = new Grid();
            Put(root, board, 0, 49, W, H);
            board.Children.Add(rink = new Rink(this));
            rink.MouseMove += delegate(object sender, MouseEventArgs e) {
                if (phase == Phase.Playing) { mouseX = e.GetPosition(rink).X; mouse = true; }
            };
            rink.MouseLeftButtonDown += delegate { Focus(); };
            board.Children.Add(pauseShade = new Border { Background = Solid("#990B0E1A"), CornerRadius = new CornerRadius(18) });
            board.Children.Add(point = Label("", 18, White));
            board.Children.Add(result = Label("", 23, White));
            result.Margin = new Thickness(0, 0, 0, 66);
            board.Children.Add(start = ActionButton("Play", 16, Mint, Ink));
            start.Width = 150;
            start.Height = 44;
            start.Click += delegate { Play(); };

            var controls = Label("Mouse, A/D or \u2190 \u2192   \u00b7   Space pauses", 12.5, Muted);
            controls.TextAlignment = TextAlignment.Left;
            controls.FontWeight = FontWeights.Normal;
            Put(root, controls, 3, 394, 227, 40);
            Put(root, new Border { Background = Surface, CornerRadius = new CornerRadius(12) }, 246, 394, 168, 40);
            Put(root, casual = ActionButton("Casual", 13, Clear, Muted), 249, 397, 81, 34);
            Put(root, hard = ActionButton("Expert", 13, Clear, Muted), 330, 397, 81, 34);
            casual.Click += delegate { Difficulty(false); };
            hard.Click += delegate { Difficulty(true); };
            Difficulty(false);
            Reset();
            PreviewKeyDown += OnInput;
            PreviewKeyUp += OnInput;
            IsKeyboardFocusWithinChanged += delegate { if (!IsKeyboardFocusWithin) Pause(); };
            Unloaded += delegate { Pause(); };
        }

        static SolidColorBrush Solid(string rgb)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(rgb));
            b.Freeze();
            return b;
        }
        static void Put(Canvas canvas, FrameworkElement e, double x0, double y0, double width, double height)
        {
            var wrapper = new Grid { Width = width, Height = height };
            wrapper.Children.Add(e);
            Canvas.SetLeft(wrapper, x0);
            Canvas.SetTop(wrapper, y0);
            canvas.Children.Add(wrapper);
        }
        static TextBlock Label(string text, double size, Brush color)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = color,
                FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        }
        static Button ActionButton(string text, double size, Brush bg, Brush fg)
        {
            var frame = new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(size > 14 ? 15 : 10));
            frame.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            frame.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            frame.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            frame.AppendChild(content);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = frame };
            var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.BorderBrushProperty, Solid("#A6FFFFFF")));
            template.Triggers.Add(hover);
            var pressed = new Trigger { Property = Button.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(OpacityProperty, 0.73));
            template.Triggers.Add(pressed);
            return new Button { Content = text, Template = template, Cursor = Cursors.Hand, FontSize = size,
                BorderBrush = Clear, FontWeight = FontWeights.SemiBold, Foreground = fg, Background = bg };
        }

        public void SetActive(bool value)
        {
            active = value;
            if (!active) Pause();
        }
        void Difficulty(bool chooseExpert)
        {
            expert = chooseExpert;
            reaction = 0;
            hard.Background = expert ? Selected : Clear;
            hard.Foreground = expert ? White : Muted;
            casual.Background = expert ? Clear : Selected;
            casual.Foreground = expert ? Muted : White;
            AutomationProperties.SetHelpText(hard, expert ? "Selected" : "Faster opponent");
            AutomationProperties.SetHelpText(casual, expert ? "Slower opponent" : "Selected");
            if (phase == Phase.Playing) Focus();
        }
        void OnInput(object sender, KeyEventArgs e)
        {
            if (!active || (e.IsDown && Keyboard.Modifiers != ModifierKeys.None)) return;
            if (e.Key == Key.Space && !(e.OriginalSource is Button))
            {
                if (e.IsDown && !e.IsRepeat) { if (phase == Phase.Playing) Pause(); else Play(); }
                e.Handled = true;
                return;
            }
            if (phase != Phase.Playing) return;
            if (e.Key == Key.Left || e.Key == Key.A) left = e.IsDown;
            else if (e.Key == Key.Right || e.Key == Key.D) right = e.IsDown;
            else return;
            mouse = false;
            e.Handled = true;
        }
        void Reset()
        {
            StopMotion();
            phase = Phase.Ready;
            playerScore = botScore = 0;
            Serve(true);
            UpdateControls();
        }
        void Play()
        {
            if (!active || phase == Phase.Playing) return;
            if (phase == Phase.End) Reset();
            Focus();
            phase = Phase.Playing;
            UpdateControls();
            clock.Restart();
            CompositionTarget.Rendering += Frame;
        }
        void StopMotion()
        {
            CompositionTarget.Rendering -= Frame;
            clock.Reset();
            mouse = left = right = false;
        }
        void Pause()
        {
            if (phase != Phase.Playing) return;
            StopMotion();
            phase = Phase.Paused;
            UpdateControls();
        }
        void UpdateControls()
        {
            bool playing = phase == Phase.Playing, paused = phase == Phase.Paused, ended = phase == Phase.End;
            you.Text = playerScore.ToString();
            nox.Text = botScore.ToString();
            start.Visibility = playing ? Visibility.Collapsed : Visibility.Visible;
            start.Content = paused ? "Resume" : ended ? "Play again" : "\u25B6   Play";
            start.Margin = new Thickness(0, paused || ended ? 44 : 0, 0, 0);
            topAction.Visibility = playing || paused ? Visibility.Visible : Visibility.Collapsed;
            topAction.Content = paused ? "Restart" : "Pause";
            hint.Visibility = playing || paused ? Visibility.Collapsed : Visibility.Visible;
            result.Visibility = pauseShade.Visibility = paused || ended ? Visibility.Visible : Visibility.Collapsed;
            result.Text = paused ? "Paused" : playerScore == Goal ? "You win!" : "Nox wins";
            result.Foreground = paused ? White : playerScore == Goal ? Mint : Lilac;
            point.Visibility = playing && serveDelay > 0 && playerScore + botScore > 0 ? Visibility.Visible : Visibility.Collapsed;
            point.Text = playerPoint ? "Your point" : "Nox scores";
            point.Foreground = playerPoint ? Mint : Lilac;
            rink.InvalidateVisual();
        }
        void Serve(bool first)
        {
            player = bot = x = aim = W/2;
            y = H/2;
            reaction = 0;
            burstAge = 1;
            trailDelay = 0;
            for (int i = 0; i < trail.Length; i++) trail[i] = new Point(x, y);
            speed = 246;
            double angle = (0.30 + random.NextDouble() * 0.37) * (random.Next(2) == 0 ? 1 : -1);
            vx = speed * Math.Sin(angle);
            vy = speed * Math.Cos(angle) * ((playerScore + botScore) % 2 == 0 ? -1 : 1);
            serveDelay = first ? 0.55 : 1.12;
        }
        void Score(bool won)
        {
            playerPoint = won;
            if (won) ++playerScore; else ++botScore;
            Serve(false);
            if (playerScore == Goal || botScore == Goal)
            {
                StopMotion();
                phase = Phase.End;
                if(MatchFinished!=null)MatchFinished(playerScore==Goal);
            }
            UpdateControls();
        }
        void Frame(object sender, EventArgs e)
        {
            if (phase != Phase.Playing) return;
            double dt = Math.Min(clock.Elapsed.TotalSeconds, 0.050);
            clock.Restart();
            // Small substeps protect against low frame rates and fast edge rebounds.
            while (dt > 0 && phase == Phase.Playing)
            {
                double step = Math.Min(dt, 1.0/180);
                Advance(step);
                dt -= step;
            }
            rink.InvalidateVisual();
        }
        static double Limit(double v, double low, double high) { return Math.Max(low, Math.Min(high, v)); }
        void Advance(double dt)
        {
            double movement = mouse ? Limit(mouseX - player, -950 * dt, 950 * dt) :
                ((right ? 1 : 0) - (left ? 1 : 0)) * 460 * dt;
            player = Limit(player + movement, Wall + HalfPlayer, W - Wall - HalfPlayer);
            if (serveDelay > 0)
            {
                serveDelay -= dt;
                if (serveDelay <= 0) point.Visibility = Visibility.Collapsed;
                return;
            }
            reaction -= dt;
            if (reaction <= 0)
            {
                reaction = expert ? 0.105 : 0.180;
                if (vy < 0)
                {
                    // Fold the projected intercept into the rink after any rail bounces.
                    const double edge = Wall + Radius, span = W - 2 * edge;
                    double ahead = (y - TopY - Hit) / -vy;
                    double projected = x + vx * ahead * (expert ? 0.90 : 0.65);
                    double m = Math.Abs((projected - edge) % (2 * span));
                    aim = edge + Math.Min(m, 2 * span - m) + (random.NextDouble() - 0.5) * (expert ? 39 : 70);
                }
                else aim = W/2 + (x - W/2) * 0.20;
                aim = Limit(aim, Wall + HalfBot, W - Wall - HalfBot);
            }
            double stride = dt * (expert ? 228 : 156);
            bot += Limit(aim - bot, -stride, stride);
            burstAge += dt;
            trailDelay -= dt;
            if (trailDelay < 0)
            {
                trailDelay += 0.012;
                Array.Copy(trail, 0, trail, 1, trail.Length - 1);
                trail[0] = new Point(x, y);
            }
            double previousY = y;
            x += vx * dt;
            y += vy * dt;
            if (x < Wall + Radius || x > W - Wall - Radius)
            {
                x = Limit(x, Wall + Radius, W - Wall - Radius);
                vx = -vx;
                Burst(White);
            }
            if (vy > 0 && previousY < BottomY - Hit && y >= BottomY - Hit && Math.Abs(x - player) < HalfPlayer + Radius*0.7)
                Rebound((x - player) / HalfPlayer, true);
            else if (vy < 0 && previousY > TopY + Hit && y <= TopY + Hit && Math.Abs(x - bot) < HalfBot + Radius*0.7)
                Rebound((x - bot) / HalfBot, false);
            else if (y < -Radius || y > H + Radius) Score(y < 0);
        }
        void Rebound(double offset, bool human)
        {
            double steering = Limit(offset + 0.21 * vx / speed, -1, 1);
            if (!human) steering = Limit(steering + random.NextDouble() * 0.36 - 0.18, -1, 1);
            speed = Math.Min(505, speed + 22);
            vx = speed * Math.Sin(steering * 1.08);
            vy = speed * Math.Cos(steering * 1.08) * (human ? -1 : 1);
            y = human ? BottomY - Hit : TopY + Hit;
            Burst(human ? Mint : Lilac);
        }
        void Burst(Brush color)
        {
            burstAge = 0; burstX = x; burstY = y; burstColor = color;
        }

        sealed class Rink : FrameworkElement
        {
            readonly OrbitRally game;
            readonly DrawingGroup backdrop = new DrawingGroup();
            readonly Pen outline = new Pen(Solid("#384356"), 1);
            readonly Pen detail = new Pen(Solid("#243040"), 1);
            readonly Brush haze = Solid("#2885EAFE"), ice = Solid("#B1D6F0FF");

            public Rink(OrbitRally owner)
            {
                game = owner;
                Clip = new RectangleGeometry(new Rect(0, 0, W, H), 18, 18);
                var gradient = new LinearGradientBrush();
                gradient.StartPoint = new Point(0, 0);
                gradient.EndPoint = new Point(0, 1);
                gradient.GradientStops.Add(new GradientStop(Color.FromRgb(34,31,59), 0));
                gradient.GradientStops.Add(new GradientStop(Color.FromRgb(13,17,30), 0.5));
                gradient.GradientStops.Add(new GradientStop(Color.FromRgb(15,41,49), 1));
                using (var dc = backdrop.Open())
                {
                    dc.DrawRoundedRectangle(gradient, outline, new Rect(.5, .5, W-1, H-1), 18, 18);
                    var star = Solid("#375E7798");
                    for (int j = -6; j <= 6; ++j)
                        for (int i = -8; i <= 8; ++i)
                            dc.DrawEllipse(star, null, new Point(W/2 + i*22, H/2 + j*22), .85, .85);
                    var center = new Point(W/2, H/2);
                    var stripe = new Pen(Solid("#3C485C"), 1) { DashStyle = new DashStyle(new double[] { 5, 6 }, 0) };
                    dc.DrawLine(stripe, new Point(9,H/2), new Point(W-9,H/2));
                    dc.DrawEllipse(null, detail, center, 68, 68);
                    dc.DrawEllipse(null, outline, center, 57, 57);
                    dc.PushTransform(new RotateTransform(-26, W/2, H/2));
                    dc.DrawEllipse(null, detail, center, 110, 37);
                    dc.DrawEllipse(Mint, null, new Point(W/2-110,H/2), 3, 3);
                    dc.DrawEllipse(Lilac, null, new Point(W/2+110,H/2), 3, 3);
                    dc.Pop();
                    foreach (double side in new double[] { 5, W-8 })
                    {
                        dc.DrawRoundedRectangle(Solid("#6871D5D9"), null, new Rect(side,H/2+15,3,100), 1.5, 1.5);
                        dc.DrawRoundedRectangle(Solid("#689882F4"), null, new Rect(side,H/2-115,3,100), 1.5, 1.5);
                    }
                }
                backdrop.Freeze();
            }
            static void Paddle(DrawingContext dc, double x0, double y0, double half, Brush tone)
            {
                dc.PushOpacity(.09);
                dc.DrawRoundedRectangle(tone, null, new Rect(x0-half-6,y0-11,2*half+12,22), 11, 11);
                dc.Pop();
                dc.PushOpacity(.22);
                dc.DrawRoundedRectangle(tone, null, new Rect(x0-half-2,y0-7,2*half+4,14), 7, 7);
                dc.Pop();
                dc.DrawRoundedRectangle(tone, null, new Rect(x0-half,y0-HalfHeight,2*half,2*HalfHeight), 5, 5);
                dc.PushOpacity(.62);
                dc.DrawRoundedRectangle(White, null, new Rect(x0-half+5,y0-4,2*half-10,2), 1, 1);
                dc.Pop();
            }
            protected override void OnRender(DrawingContext dc)
            {
                dc.DrawDrawing(backdrop);
                Paddle(dc, game.bot, TopY, HalfBot, Lilac);
                Paddle(dc, game.player, BottomY, HalfPlayer, Mint);
                if (game.phase == Phase.Ready || game.phase == Phase.End ||
                    (game.serveDelay > 0 && game.playerScore + game.botScore > 0)) return;
                if (game.burstAge < .24)
                {
                    double progress = game.burstAge / .24;
                    double dist = 8 + progress * 24;
                    dc.PushOpacity(1 - progress);
                    for (int i = 0; i < 9; ++i)
                    {
                        double angle = 2 * Math.PI * i / 9;
                        dc.DrawEllipse(game.burstColor, null, new Point(game.burstX + dist * Math.Cos(angle),
                            game.burstY + dist * Math.Sin(angle)), 1.55, 1.55);
                    }
                    dc.Pop();
                }
                for (int i = game.trail.Length - 1; i >= 0; --i)
                {
                    double weight = 1 - (double)i / game.trail.Length;
                    dc.PushOpacity(.48 * weight);
                    dc.DrawEllipse(ice, null, game.trail[i], Radius * weight, Radius * weight);
                    dc.Pop();
                }
                var ball = new Point(game.x, game.y);
                dc.DrawEllipse(haze, null, ball, 16, 16);
                dc.DrawEllipse(haze, null, ball, 11, 11);
                dc.DrawEllipse(White, null, ball, Radius, Radius);
            }
        }
    }
}
