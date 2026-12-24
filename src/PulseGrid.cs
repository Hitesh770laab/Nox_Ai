using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Nox
{
    // The only scheduled work is a short pause before Nox replies to a move.
    internal sealed class PulseGrid : Grid
    {
        static readonly Brush Aqua = Paint("#66E5D6"), Lilac = Paint("#B6A0FF"),
            Ink = Paint("#F3F6FF"), Muted = Paint("#99A5BD"), Surface = Paint("#1B202B"),
            Line = Paint("#2A3242"), Hover = Paint("#47576C"), Empty = Paint("#404C60"),
            BlueTile = Paint("#193036"), PurpleTile = Paint("#2A263D"),
            BlueWin = Paint("#224F50"), PurpleWin = Paint("#433662"),
            Selected = Paint("#323C4E"), Well = Paint("#161A24");

        readonly Button[] tiles = new Button[25];
        readonly TextBlock playerScore = Label("0", 18, Ink);
        readonly TextBlock botScore = Label("0", 18, Ink);
        readonly TextBlock status = Label("", 15, Aqua);
        readonly TextBlock resetText = Label("Restart", 13, Ink);
        readonly Button casual, expert, reset;
        readonly DispatcherTimer reply = new DispatcherTimer();
        readonly Random random = new Random();
        int human, computer, humanWins, computerWins;
        bool waiting, finished, hard, active = true;
        public event Action<bool> RoundFinished;

        public PulseGrid()
        {
            System.Windows.Documents.TextElement.SetFontFamily(this, new FontFamily("Segoe UI"));
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(56) });
            RowDefinitions.Add(new RowDefinition());
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(54) });

            Grid head = new Grid();
            head.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
            head.RowDefinitions.Add(new RowDefinition());
            head.Children.Add(Score(true, playerScore));
            head.Children.Add(Score(false, botScore));
            head.Children.Add(status);
            TextBlock rule = Label("Connect four in a row, column or diagonal.", 12, Muted);
            rule.FontWeight = FontWeights.Normal;
            SetRow(rule, 1);
            head.Children.Add(rule);
            Children.Add(head);

            UniformGrid board = new UniformGrid { Rows = 5, Columns = 5, Width = 310, Height = 310 };
            KeyboardNavigation.SetDirectionalNavigation(board, KeyboardNavigationMode.Contained);
            KeyboardNavigation.SetTabNavigation(board, KeyboardNavigationMode.Once);
            ControlTemplate tileTemplate = RoundedButton(11, Aqua);
            for (int i = 0; i < tiles.Length; ++i)
            {
                int square = i;
                Button tile = new Button { Margin = new Thickness(3), Template = tileTemplate,
                    BorderThickness = new Thickness(1), FocusVisualStyle = null };
                tile.Click += delegate { Play(square); };
                tiles[i] = tile;
                board.Children.Add(tile);
            }
            Viewbox scale = new Viewbox { Child = board, Stretch = Stretch.Uniform };
            SetRow(scale, 1);
            Children.Add(scale);

            Grid footer = new Grid { Height = 38, VerticalAlignment = VerticalAlignment.Bottom };
            footer.ColumnDefinitions.Add(new ColumnDefinition());
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(124) });
            UniformGrid levels = new UniformGrid { Columns = 2 };
            casual = ActionButton(Label("Casual", 13, Ink));
            expert = ActionButton(Label("Expert", 13, Ink));
            casual.Click += delegate { Difficulty(false); };
            expert.Click += delegate { Difficulty(true); };
            levels.Children.Add(casual);
            levels.Children.Add(expert);
            footer.Children.Add(new Border { Background = Well, BorderBrush = Line,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
                Padding = new Thickness(2), Child = levels, Margin = new Thickness(0, 0, 12, 0) });
            StackPanel replay = new StackPanel { Orientation = Orientation.Horizontal };
            replay.Children.Add(new Path { Stroke = Ink, StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, Margin = new Thickness(0, 0, 7, 0),
                Data = Geometry.Parse("M 2,7 A 6.5,6.5 0 1 1 2.7,12 M 2,2.5 L 2,7.5 7,7.5") });
            replay.Children.Add(resetText);
            reset = ActionButton(replay);
            reset.Background = Surface;
            reset.BorderBrush = Line;
            reset.Click += delegate { StartRound(); };
            AutomationProperties.SetName(reset, "Start a new round");
            SetColumn(reset, 1);
            footer.Children.Add(reset);
            SetRow(footer, 2);
            Children.Add(footer);

            reply.Interval = TimeSpan.FromMilliseconds(420);
            reply.Tick += Reply;
            Unloaded += delegate { reply.Stop(); };
            Loaded += delegate { SetActive(active); };
            Difficulty(false);
            StartRound();
        }

        public void SetActive(bool value)
        {
            active = value;
            reply.Stop();
            if (active && waiting) reply.Start();
        }

        void Difficulty(bool expertMode)
        {
            hard = expertMode;
            casual.Background = hard ? Brushes.Transparent : Selected;
            expert.Background = hard ? Selected : Brushes.Transparent;
            ((TextBlock)casual.Content).Foreground = hard ? Muted : Ink;
            ((TextBlock)expert.Content).Foreground = hard ? Ink : Muted;
            AutomationProperties.SetName(casual, hard ? "Casual" : "Casual, selected");
            AutomationProperties.SetName(expert, hard ? "Expert, selected" : "Expert");
        }

        void StartRound()
        {
            human = computer = 0;
            finished = waiting = false;
            reply.Stop();
            resetText.Text = "Restart";
            Draw(-1, 0);
        }

        void Play(int index)
        {
            int bit = 1 << index;
            if (!active || waiting || finished || ((human | computer) & bit) != 0) return;
            human |= bit;
            AfterMove(index, true);
            if (waiting) reply.Start();
        }

        void Reply(object sender, EventArgs args)
        {
            reply.Stop();
            if (!waiting || !active) return;
            int index = Strategy.Choose(computer, human, hard, random);
            computer |= 1 << index;
            AfterMove(index, false);
        }

        void AfterMove(int last, bool player)
        {
            int win = Strategy.Win(player ? human : computer);
            if (win != 0)
            {
                if (player) playerScore.Text = (++humanWins).ToString();
                else botScore.Text = (++computerWins).ToString();
            }
            finished = win != 0 || (human | computer) == Strategy.Full;
            waiting = !finished && player;
            if (finished) resetText.Text = "Play again";
            Draw(last, win);
            if(finished && RoundFinished!=null)RoundFinished(win!=0 && player);
        }

        void Draw(int last, int win)
        {
            int focus = Array.IndexOf(tiles, Keyboard.FocusedElement as Button);
            bool won = win != 0 && (win & human) != 0;
            status.Text = finished ? (win == 0 ? "Draw" : won ? "You win!" : "Nox wins")
                : waiting ? "Thinking..." : "Your move";
            status.Foreground = finished && win == 0 ? Ink : waiting || (finished && !won) ? Lilac : Aqua;
            for (int i = 0; i < tiles.Length; ++i)
            {
                Button tile = tiles[i];
                int bit = 1 << i;
                bool mine = (human & bit) != 0, taken = mine || (computer & bit) != 0;
                bool highlight = (win & bit) != 0;
                tile.Background = !taken ? Surface : mine ? (highlight ? BlueWin : BlueTile)
                                                           : (highlight ? PurpleWin : PurpleTile);
                tile.BorderBrush = highlight || (i == last && win == 0) ? (mine ? Aqua : Lilac) : Line;
                tile.BorderThickness = new Thickness(highlight ? 2 : 1);
                tile.Content = taken ? Mark(mine, 26) : new Ellipse { Width = 4, Height = 4, Fill = Empty };
                tile.IsEnabled = !taken && !finished;
                tile.IsHitTestVisible = !waiting && tile.IsEnabled;
                tile.Cursor = tile.IsHitTestVisible ? Cursors.Hand : Cursors.Arrow;
                string label = !taken ? "empty" : mine ? "your ring" : "Nox cross";
                AutomationProperties.SetName(tile, String.Format("Row {0}, column {1}, {2}", i / 5 + 1, i % 5 + 1, label));
            }
            // Keep the board usable with arrow keys after a selected tile is filled.
            if (focus >= 0 && InputManager.Current.MostRecentInputDevice is KeyboardDevice)
            {
                if (finished) { reset.Focus(); return; }
                for (int offset = 0; offset < tiles.Length; ++offset)
                {
                    Button target = tiles[(focus + offset) % tiles.Length];
                    if (target.IsEnabled) { target.Focus(); break; }
                }
            }
        }

        static Brush Paint(string hex)
        {
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        static TextBlock Label(string text, double size, Brush color)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = color, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }

        static FrameworkElement Score(bool player, TextBlock score)
        {
            StackPanel panel = new StackPanel { Orientation = Orientation.Horizontal,
                HorizontalAlignment = player ? HorizontalAlignment.Left : HorizontalAlignment.Right };
            TextBlock who = Label(player ? "You" : "Nox", 13, player ? Aqua : Lilac);
            who.Margin = new Thickness(7, 0, 7, 0);
            FrameworkElement mark = Mark(player, 15);
            panel.Children.Add(player ? mark : score);
            panel.Children.Add(who);
            panel.Children.Add(player ? score : mark);
            return panel;
        }

        static FrameworkElement Mark(bool ring, double size)
        {
            if (ring) return new Ellipse { Width = size, Height = size, Stroke = Aqua, StrokeThickness = size / 7 };
            Path x = new Path { Data = Geometry.Parse("M 3,3 L 23,23 M 23,3 L 3,23"), Stroke = Lilac,
                StrokeThickness = 4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            return new Viewbox { Child = x, Width = size, Height = size };
        }

        static Button ActionButton(FrameworkElement label)
        {
            return new Button { Content = label, Cursor = Cursors.Hand, FocusVisualStyle = null,
                Template = RoundedButton(8, Hover), BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent };
        }

        static ControlTemplate RoundedButton(double radius, Brush hover)
        {
            FrameworkElementFactory edge = new FrameworkElementFactory(typeof(Border));
            edge.Name = "frame";
            edge.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            edge.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            edge.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            edge.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            FrameworkElementFactory body = new FrameworkElementFactory(typeof(ContentPresenter));
            body.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            body.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            edge.AppendChild(body);
            ControlTemplate template = new ControlTemplate(typeof(Button)) { VisualTree = edge };
            Trigger hoverState = new Trigger { Property = IsMouseOverProperty, Value = true };
            hoverState.Setters.Add(new Setter(Border.BorderBrushProperty, hover, "frame"));
            template.Triggers.Add(hoverState);
            Trigger focused = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
            focused.Setters.Add(new Setter(Border.BorderBrushProperty, Aqua, "frame"));
            template.Triggers.Add(focused);
            Trigger pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(OpacityProperty, 0.75));
            template.Triggers.Add(pressed);
            return template;
        }

        // A board fits in 25 bits. The 28 masks cover every possible run of four.
        internal static class Strategy
        {
            internal const int Full = (1 << 25) - 1;
            const int Victory = 100000;
            static readonly int[] Runs = MakeRuns();
            static readonly int[] Order = { 12, 7, 11, 13, 17, 6, 8, 16, 18, 2, 10, 14, 22,
                1, 3, 5, 9, 15, 19, 21, 23, 0, 4, 20, 24 };
            static readonly int[] Weights = { 0, 2, 12, 90, Victory };

            static int[] MakeRuns()
            {
                List<int> list = new List<int>();
                for (int row = 0; row < 5; ++row)
                    for (int col = 0; col < 5; ++col)
                    {
                        int start = 5 * row + col;
                        if (col < 2) list.Add(Run(start, 1));
                        if (row < 2) list.Add(Run(start, 5));
                        if (row < 2 && col < 2) list.Add(Run(start, 6));
                        if (row < 2 && col > 2) list.Add(Run(start, 4));
                    }
                return list.ToArray();
            }

            static int Run(int first, int step)
            {
                int n = 1 << first;
                return n | (n << step) | (n << (step * 2)) | (n << (step * 3));
            }

            internal static int Win(int bits)
            {
                foreach (int run in Runs) if ((bits & run) == run) return run;
                return 0;
            }

            static int Count(int bits)
            {
                int n = 0;
                while (bits != 0) { bits &= bits - 1; ++n; }
                return n;
            }

            static int Value(int ours, int theirs)
            {
                int total = 0;
                foreach (int run in Runs)
                {
                    if ((theirs & run) == 0) total += Weights[Count(ours & run)];
                    else if ((ours & run) == 0) total -= Weights[Count(theirs & run)];
                }
                return total;
            }

            static int Search(int ours, int theirs, int depth, int alpha, int beta)
            {
                if (Win(theirs) != 0) return -Victory - depth;
                if ((ours | theirs) == Full) return 0;
                if (depth == 0) return Value(ours, theirs);
                foreach (int index in Order)
                {
                    int bit = 1 << index;
                    if (((ours | theirs) & bit) != 0) continue;
                    int value = -Search(theirs, ours | bit, depth - 1, -beta, -alpha);
                    if (value > alpha) alpha = value;
                    if (alpha >= beta) break;
                }
                return alpha;
            }

            // Casual looks just one move ahead, with a preference for open lines.
            // Expert looks four moves ahead, increasing to six in the endgame.
            internal static int Choose(int ours, int theirs, bool expert, Random random)
            {
                int best = -1, score = Int32.MinValue, block = -1;
                int filled = ours | theirs;
                foreach (int i in Order)
                {
                    int bit = 1 << i;
                    if ((filled & bit) != 0) continue;
                    if (Win(ours | bit) != 0) return i;
                    if (block < 0 && Win(theirs | bit) != 0) block = i;
                }
                if (block >= 0) return block;
                int depth = Count(filled) >= 15 ? 5 : 3;
                foreach (int i in Order)
                {
                    int bit = 1 << i;
                    if ((filled & bit) != 0) continue;
                    int value = expert ? -Search(theirs, ours | bit, depth, -Victory * 2, Victory * 2)
                                       : Value(ours | bit, theirs) + random.Next(55);
                    if (value > score) { score = value; best = i; }
                }
                return best;
            }
        }
    }
}
