using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Nox
{
    // Immutable vector scenes. Sharing the drawings keeps tab changes inexpensive.
    internal static class NoxArt
    {
        private static readonly ImageSource Sky = Render(400, 144, DrawSky);
        private static readonly ImageSource Mascot = Render(400, 144, DrawMascot);
        private static readonly ImageSource Icon = Render(100, 100, DrawIcon);
        private static readonly ImageSource GridArt = Render(146, 112, DrawGrid);
        private static readonly ImageSource RallyArt = Render(146, 112, DrawRally);

        public static HeroScene Hero() { return new HeroScene(); }
        public static FrameworkElement GameArt(int index) { return Box(index == 0 ? GridArt : RallyArt, 146, 112); }
        public static FrameworkElement Face(double size)
        {
            var icon = Box(Icon, 100, 100);
            icon.Width = icon.Height = size;
            return icon;
        }

        private static Viewbox Box(ImageSource src, double w, double h)
        {
            return new Viewbox {
                Stretch = Stretch.Uniform, IsHitTestVisible = false,
                Child = new Image { Width = w, Height = h, Source = src }
            };
        }
        private static ImageSource Render(double w, double h, Action<DrawingContext> paint)
        {
            var layer = new DrawingGroup();
            using (var c = layer.Open())
            {
                var rect = new Rect(0, 0, w, h);
                c.DrawRectangle(Brushes.Transparent, null, rect);
                c.PushClip(new RectangleGeometry(rect));
                paint(c);
                c.Pop();
            }
            var src = new DrawingImage(layer);
            src.Freeze();
            return src;
        }
        private static Color ColorOf(string hex) { return (Color)ColorConverter.ConvertFromString("#" + hex); }
        private static SolidColorBrush Ink(string hex) { return new SolidColorBrush(ColorOf(hex)); }
        private static Pen Line(string hex, double width)
        {
            return new Pen(Ink(hex), width) { StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round, LineJoin=PenLineJoin.Round };
        }
        private static Brush Blend(double angle, params string[] colors)
        {
            var b = new LinearGradientBrush(Colors.White, Colors.White, angle);
            b.GradientStops.Clear();
            for (int i=0; i<colors.Length; ++i)
                b.GradientStops.Add(new GradientStop(ColorOf(colors[i]), i / (colors.Length-1.0)));
            return b;
        }
        private static void Glow(DrawingContext c, string color, double x, double y, double w, double h)
        {
            var inner = ColorOf(color);
            var outer = inner;
            outer.A = 0;
            c.DrawEllipse(new RadialGradientBrush(inner,outer), null, new Point(x,y), w,h);
        }
        private static void Path(DrawingContext c, string path, Brush fill, Pen edge=null)
        {
            c.DrawGeometry(fill, edge, Geometry.Parse(path));
        }
        private static void Star(DrawingContext c, double x, double y, double s, string color)
        {
            c.PushTransform(new TranslateTransform(x,y));
            c.PushTransform(new ScaleTransform(s,s));
            Path(c,"M0,-1 Q0.11,-0.12 0.82,0 Q0.11,0.1 0,1 Q-0.11,0.1 -0.82,0 Q-0.11,-0.12 0,-1Z",Ink(color));
            c.Pop();
            c.Pop();
        }

        private static void DrawSky(DrawingContext c)
        {
            Glow(c,"273FD9D1",170,66,135,66);
            Glow(c,"307A62E3",246,67,149,66);
            var rng = new Random(214);
            for (int i=0; i<67; i++)
            {
                var s = rng.NextDouble() * 0.85 + 0.3;
                c.DrawEllipse(Ink(i%3==0 ? "9379DEDC" : "849497EF"),null,new Point(14+rng.NextDouble()*372,8+rng.NextDouble()*120),s,s);
            }
            // Two bundles of fine, crossing filaments pass behind the robot.
            for (int i=0; i<8; i++)
            {
                double t = i/7.0;
                var path = new StreamGeometry();
                using (var g = path.Open())
                {
                    g.BeginFigure(new Point(0, 82+t*30),false,false);
                    g.BezierTo(new Point(76, 21+t*48),new Point(96, 154-t*74),new Point(200,85-t*20),true,false);
                    g.BezierTo(new Point(298, 15+t*43),new Point(323,40+95*t),new Point(400,86-t*40),true,false);
                }
                Brush b = i==0 ? Blend(0,"0057E5DB","966DEEE1","555A84AB","9EBC98FF","008375EC")
                    : Blend(0,"0057E5DB","4168E6D5","195A84AB","469D86EA","008375EC");
                c.DrawGeometry(null,new Pen(b,i==0 ? 1.2 : .65),path);
            }
            Star(c,128,34,7,"83EDE1");
            Star(c,76,85,4,"9CB6E2");
            Star(c,100,51,2.8,"FFFFFF");
            Star(c,263,91,5.5,"D6C4FF");
            Star(c,296,27,4,"A99FF4");
            Star(c,326,68,3,"CBABFF");
            Glow(c,"7235E1CF",128,34,12,12);
            Glow(c,"617B6CF5",263,91,11,11);
            Glow(c,"B306091C",200,130,48,6);
            Glow(c,"676BB7D1",201,129,26,2);
        }

        private static void DrawMascot(DrawingContext c)
        {
            c.PushTransform(new TranslateTransform(148,6));
            // Rounded ceramic body and floating gauntlets.
            Path(c,"M31,80 C25,88 33,109 43,114 Q52,118 62,113 C70,108 76,87 70,78Z",
                Blend(33,"8EA9C5","F6FAFF","B7C7EC","7375AF"), Line("ACC1E5",.8));
            Path(c,"M31,81 Q31,98 55,97 Q70,96 72,83Z",Blend(90,"9A273455","003B4470"));
            Path(c,"M47,101 Q51,104 55,101",null,Line("4A5F80",3.4));
            Path(c,"M47,101 Q51,104 55,101",null,Line("66E5D6",1.4));
            Path(c,"M26,84 C20,81 10,95 14,102 S28,96 28,88 Q28,85 26,84Z",
                Blend(33,"73D7D6","F5FCFF","7484BA"),Line("B7FFF4",.7));
            Path(c,"M77,84 C84,81 94,94 90,101 S75,96 75,88 Q75,85 77,84Z",
                Blend(40,"F3F7FD","D3DDF7","8375BE"),Line("CBCBFB",.7));
            c.PushTransform(new RotateTransform(-5,51,53));
            DrawHead(c,false,false);
            c.Pop();
            c.Pop();
        }
        private static void DrawIcon(DrawingContext c)
        {
            c.PushTransform(new TranslateTransform(-1,1));
            DrawHead(c,true,true);
            c.Pop();
        }
        private static void DrawHead(DrawingContext c, bool compact, bool showEyes)
        {
            // Swept ears are recessed behind the visor rim.
            Path(c,"M15,43 Q7,7 14,7 Q21,5 39,27 L66,26 Q84,5 91,7 Q96,10 89,44Z",
                Blend(15,"CCFFF7","FFFFFF","C5C9E9"),Line("9BAAD2",1.2));
            Path(c,"M18,37 Q13,14 17,14 L32,28 M73,27 L88,14 Q90,18 85,37Z",Blend(0,"335875","7466A7"));
            if (!compact)
            {
                Path(c,"M19,26 L18,19 L24,25 M80,25 L86,19 L85,26",Ink("6CF7E0"));
                c.DrawRoundedRectangle(Blend(90,"D9F8FF","627FAF"),Line("C8D7EF",.7),new Rect(1,45,14,26),6,6);
                c.DrawRoundedRectangle(Blend(90,"CDD4FF","7879A8"),Line("C8C1EC",.7),new Rect(89,45,14,26),6,6);
            }
            const string shell = "M6,54 C6,29 22,20 51,20 C81,20 98,29 98,54 C98,80 84,88 52,88 C21,88 6,81 6,54Z";
            Path(c,shell,Blend(61,"92F0DE","FCFFFF","DCE4F4","8C98CA"),Line("CEDCFD",1.1));
            Path(c,"M12,41 C18,25 39,21 61,23 Q22,24 18,44Z",Ink("A9FFFFFF"));
            const string visor = "M13,55 C13,37 25,32 51,32 C79,32 90,37 90,55 C90,74 80,79 51,79 C23,79 13,73 13,55Z";
            Path(c,visor,Blend(63,"284A5B","112133","080F1F","191B35"),Line("647793",compact ? 1.5 : 2.4));
            if (!compact)
            {
                Path(c,"M17,53 Q16,34 44,35 Q21,40 17,53Z",Ink("4C99F4EE"));
                Path(c,"M82,69 Q74,78 54,77",null,Line("476E78E0",1));
            }
            if (!showEyes) return;
            foreach (var x in new double[]{35,68})
            {
                Glow(c,"6C40F2DE",x,56,15,20);
                double w=compact ? 13 : 10, h=compact ? 25 : 20;
                c.DrawRoundedRectangle(Blend(90,"BDFFF5","6CFFE6","41DFC9"),null,new Rect(x-w/2,56-h/2,w,h),w/2,w/2);
            }
        }

        internal sealed class HeroScene : Viewbox
        {
            readonly TranslateTransform skySlide=new TranslateTransform();
            readonly TranslateTransform floatLift=new TranslateTransform();
            readonly TranslateTransform gaze=new TranslateTransform();
            readonly ScaleTransform blink=new ScaleTransform();
            readonly Image glints;
            public FrameworkElement PointerSurface { get; private set; }

            public HeroScene()
            {
                var scene=new Grid { Width=400,Height=144,ClipToBounds=true };
                scene.Children.Add(new Image { Source=Sky,RenderTransform=skySlide,IsHitTestVisible=false });
                var robot=new Grid { RenderTransform=floatLift,IsHitTestVisible=false };
                robot.Children.Add(new Image { Source=Mascot });
                var eyeLayer=new Grid { RenderTransform=new RotateTransform(-5,199,59) };
                glints=new Image { Source=Render(400,144,delegate(DrawingContext c) {
                    Glow(c,"8A39F7DF",183,62,18,23);
                    Glow(c,"8A39F7DF",216,62,18,23);
                }) };
                eyeLayer.Children.Add(glints);
                var eyes=new Image { Source=Render(400,144,delegate(DrawingContext c) {
                    foreach(double x in new[]{183.0,216.0})
                        c.DrawRoundedRectangle(Blend(90,"D5FFF7","80FFE9","44D8C9"),null,new Rect(x-5,52,10,20),5,5);
                }) };
                blink.CenterY=62;
                var eyeTransforms=new TransformGroup();
                eyeTransforms.Children.Add(blink);
                eyeTransforms.Children.Add(gaze);
                eyes.RenderTransform=eyeTransforms;
                eyeLayer.Children.Add(eyes);
                robot.Children.Add(eyeLayer);
                scene.Children.Add(robot);
                PointerSurface=scene;
                Child=scene;
                Stretch=Stretch.Uniform;
                IsHitTestVisible=false;
            }

            public void Pose(double time,double x,double y,double eyelid)
            {
                floatLift.X=x*1.7;
                floatLift.Y=2.5*Math.Sin(time*1.6)+y*1.4;
                skySlide.X=-2.5*x+2*Math.Sin(time*.57);
                gaze.X=5.5*x;
                gaze.Y=3.7*y;
                blink.ScaleY=eyelid;
                glints.Opacity=.29+.46*eyelid;
            }
        }

        private static void DrawGrid(DrawingContext c)
        {
            Glow(c,"396959D0",76,52,68,53);
            Glow(c,"2C2EE2D7",47,68,46,42);
            c.PushTransform(new MatrixTransform(1,-.23,.38,.84,17,29));
            var box = new Rect(-3,-3,86,86);
            c.PushTransform(new TranslateTransform(-1.6,4.0));
            c.DrawRoundedRectangle(Blend(0,"586790","2F545E","5C549F"),null,box,8,8);
            c.Pop();
            c.DrawRoundedRectangle(Blend(20,"1A2535","111628"),Line("7E8BC5",1),box,8,8);
            string[] cells={"...X.",".OX..",".OOX.","XO.O.","..X.."};
            for (int row=0; row<5; row++)
            for (int col=0; col<5; col++)
            {
                double x=col*16+8, y=row*16+8;
                char mark = cells[row][col];
                string shade = mark=='O' ? "20434E" : mark=='X' ? "363052" : "242D40";
                c.DrawRoundedRectangle(Ink(shade),Line("32415D",.6),new Rect(x-7,y-7,14,14),2.8,2.8);
                if (mark=='O')
                    c.DrawEllipse(null,Line("6DFAE3",2.25),new Point(x,y),4.05,4.05);
                else if (mark=='X')
                {
                    c.DrawLine(Line("C2A7FF",2.3),new Point(x-3.5,y-3.5),new Point(x+3.5,y+3.5));
                    c.DrawLine(Line("C2A7FF",2.3),new Point(x-3.5,y+3.5),new Point(x+3.5,y-3.5));
                }
                else c.DrawEllipse(Ink("52617E"),null,new Point(x,y),.9,.9);
            }
            c.Pop();
            Star(c,20,62,5,"83EDE1");
            Star(c,117,26,6,"B9A9FF");
        }
        private static void DrawRally(DrawingContext c)
        {
            Glow(c,"347452EA",71,42,70,42);
            Glow(c,"2A39DFDC",77,85,68,25);
            c.PushTransform(new RotateTransform(-9,73,56));
            const string board = "M43,16 L103,16 Q107,16 108,21 L123,91 Q124,97 118,97 L28,97 Q22,97 23,91 L38,21 Q39,16 43,16Z";
            c.PushTransform(new TranslateTransform(0,4));
            Path(c,board,Blend(90,"4E4481","327681"));
            c.Pop();
            Path(c,board,Blend(90,"332556","13182B","193841"), new Pen(Blend(90,"A482F5","6369AF","59CABF"),1.4));
            c.DrawLine(new Pen(Ink("808598C3"),1.2){DashStyle=DashStyles.Dash},new Point(33,52),new Point(113,52));
            c.DrawEllipse(null,Line("666678AF",1.1),new Point(73,52),12,10);
            Glow(c,"926A54F8",84,25,25,13);
            Glow(c,"8131E5D9",57,86,28,13);
            c.DrawRoundedRectangle(Ink("825CDE"),null,new Rect(71,23,27,6),3,3);
            c.DrawRoundedRectangle(Ink("D8BDFF"),null,new Rect(71,21,27,5),3,3);
            c.DrawRoundedRectangle(Ink("319A98"),null,new Rect(38,84,37,8),4,4);
            c.DrawRoundedRectangle(Ink("79FBE1"),null,new Rect(38,82,37,6),3,3);
            Path(c,"M87,25 L108,46 L72,71 L67,64 L104,46Z",Blend(90,"00C6B7FF","8FA794FA","ED91F3FE"));
            Glow(c,"A263E4FF",69,67,16,16);
            c.DrawEllipse(Ink("E4FFFF"),null,new Point(69,67),5.3,5.3);
            Star(c,106,46,6,"D0BDFF");
            c.Pop();
            Star(c,22,51,5,"85EEE0");
            Star(c,119,20,5.5,"B9A9FF");
        }
    }
}
