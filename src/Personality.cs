using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace Nox
{
    internal sealed partial class Dock
    {
        static readonly Brush TabBorder=Gradient(4,"#405569","#315A63","#494068");
        static readonly Brush TabBody=Gradient(90,"#18273C","#0B1221","#141329");
        static readonly Brush ActiveTab=Gradient(13,"#1A404B","#203444","#303057");
        static readonly Brush ComposerFill=Gradient(36,"#172536","#171E2E","#25223D");
        static readonly Brush ComposerEdge=Gradient(135,"#426478","#333E59","#555075");
        static readonly Brush AccentLine=Gradient(0,"#004DE9D0","#705DEBDC","#536E8FFF","#76C0A7FF","#00C0A7FF");
        static readonly Brush EyeMint=Gradient(90,"#D5FFFC","#84FFF0","#42DACB");
        static readonly Brush EyeViolet=Gradient(90,"#F2E9FF","#CEAFFF","#9875F3");

        readonly Stopwatch expressionTime=Stopwatch.StartNew();
        readonly DispatcherTimer pointerTimer=new DispatcherTimer(DispatcherPriority.Background) {
            Interval=TimeSpan.FromMilliseconds(48)
        };
        readonly TranslateTransform visorLean=new TranslateTransform();
        readonly TranslateTransform eyeLook=new TranslateTransform();
        readonly ScaleTransform eyeSquash=new ScaleTransform();
        readonly ScaleTransform signalGlow=new ScaleTransform();
        readonly RadialGradientBrush auroraMint=Glow("#404BE4DA",.72,.65,new Point(.16,.05));
        readonly RadialGradientBrush auroraViolet=Glow("#516E50E4",.74,.78,new Point(.94,.24));
        readonly RadialGradientBrush irisHalo=Glow("#B849FFE2",.5,.5,new Point(.5,.5));
        Border eyeLight, tabAccent;
        NoxArt.HeroScene heroScene;
        bool expressionRendering, closeToTab;
        double lastFrame, eyeX, eyeY, tabNear, blinkStart=-10, nextBlink=5.4, alertUntil;
        double targetX,targetY,targetNear;
        Point auroraPoint=new Point(.16,.05), targetAurora=new Point(.16,.05);

        internal static Brush Gradient(double angle,params string[] colors)
        {
            var brush=new LinearGradientBrush(Colors.Transparent,Colors.Transparent,angle);
            brush.GradientStops.Clear();
            for(int i=0;i<colors.Length;i++)
                brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(colors[i]),i/(colors.Length-1.0)));
            brush.Freeze();
            return brush;
        }

        static RadialGradientBrush Glow(string hex,double radiusX,double radiusY,Point center)
        {
            var tint=(Color)ColorConverter.ConvertFromString(hex);
            var brush=new RadialGradientBrush {
                RadiusX=radiusX,RadiusY=radiusY,Center=center,GradientOrigin=center
            };
            brush.GradientStops.Add(new GradientStop(tint,0));
            tint.A=(byte)(tint.A*.45);
            brush.GradientStops.Add(new GradientStop(tint,.47));
            tint.A=0;
            brush.GradientStops.Add(new GradientStop(tint,1));
            return brush;
        }

        void BuildPersonality()
        {
            docklet=Box(null,TabBody,0,0,TabBorder);
            docklet.CornerRadius=new CornerRadius(0,0,17,17);
            docklet.BorderThickness=new Thickness(1,0,1,1);
            docklet.Width=TabWidth;
            docklet.Height=TabHeight;
            docklet.HorizontalAlignment=HorizontalAlignment.Center;
            docklet.VerticalAlignment=VerticalAlignment.Top;
            docklet.Cursor=System.Windows.Input.Cursors.Hand;
            AutomationProperties.SetName(docklet,"Open Nox");

            var front=new Grid { ClipToBounds=true };
            eyeLight=Add(front,new Border {
                Width=75,Height=24,Background=irisHalo,Opacity=.37,
                RenderTransform=visorLean
            });
            var visor=Add(front,Box(null,ColorOf("#D10B1728"),10,0,ColorOf("#605D91A5")));
            visor.Width=47;
            visor.Height=18;
            visor.RenderTransform=visorLean;
            visor.Child=new Grid();
            leftEye=Dot(EyeMint,5);
            rightEye=Dot(EyeMint,5);
            leftEye.Height=rightEye.Height=9;
            var eyes=Align(Row(leftEye,Gap(rightEye,7)));
            var eyeMotion=new TransformGroup();
            eyeMotion.Children.Add(eyeSquash);
            eyeMotion.Children.Add(eyeLook);
            eyes.RenderTransformOrigin=new Point(.5,.5);
            eyes.RenderTransform=eyeMotion;
            ((Grid)visor.Child).Children.Add(eyes);

            tabAccent=Add(front,new Border {
                Background=AccentLine,Width=70,Height=1,Opacity=.55,
                VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,2)
            });
            signal=Add(front,Align(Gap(Dot(Lilac,4),0,0,8),HorizontalAlignment.Right));
            signal.Visibility=Visibility.Hidden;
            signal.RenderTransformOrigin=new Point(.5,.5);
            signal.RenderTransform=signalGlow;
            docklet.Child=front;
            docklet.MouseLeftButtonDown+=delegate{Open();};

            Add(panelContent,new Border{ Background=auroraMint,IsHitTestVisible=false });
            Add(panelContent,new Border{ Background=auroraViolet,IsHitTestVisible=false });
            pointerTimer.Tick+=delegate{SamplePointer();};
            IsVisibleChanged+=delegate{SyncPersonality();};
        }

        bool CanExpress()
        {
            return !quitting && !dialog && !ToolsData.Quiet && IsVisible && (!expanded || (page!=GridGame && page!=Rally))
                && SystemParameters.ClientAreaAnimation;
        }

        void React(bool record)
        {
            if(ToolsData.Quiet || !SystemParameters.ClientAreaAnimation || !IsVisible || gameHidden)return;
            if(!expanded)
            {
                double now=expressionTime.Elapsed.TotalSeconds;
                blinkStart=now;
                alertUntil=now+.9;
                nextBlink=now+5.4;
                SamplePointer();
                return;
            }
            if(!record || headerFace==null)return;
            var scale=new ScaleTransform(1,1);
            headerFace.RenderTransformOrigin=new Point(.5,.5);
            headerFace.RenderTransform=scale;
            var celebration=new DoubleAnimationUsingKeyFrames {FillBehavior=FillBehavior.Stop};
            celebration.KeyFrames.Add(new EasingDoubleKeyFrame(1.18,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(145))));
            celebration.KeyFrames.Add(new EasingDoubleKeyFrame(.94,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(285))));
            celebration.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(450))));
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,celebration);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,celebration);
        }

        void SyncPersonality()
        {
            if(CanExpress())
            {
                pointerTimer.Start();
                SamplePointer();
            }
            else StopPersonality();
        }

        void StopPersonality()
        {
            pointerTimer.Stop();
            StopExpressionFrames();
            closeToTab=false;
            eyeX=eyeY=tabNear=0;
            blinkStart=-10;
            nextBlink=expressionTime.Elapsed.TotalSeconds+5.4;
            alertUntil=0;
            auroraPoint=targetAurora=new Point(.16,.05);
            DrawExpression(0,1);
        }

        void StopExpressionFrames()
        {
            if(!expressionRendering)return;
            CompositionTarget.Rendering-=AdvanceExpression;
            expressionRendering=false;
        }

        static double Clamp(double value,double low,double high)
        {
            return Math.Max(low,Math.Min(high,value));
        }

        void SamplePointer()
        {
            if(!CanExpress()) { StopPersonality();return; }
            // Convert the actual pointer position into WPF units for scaled displays.
            // Only move the artwork. The pointer and the clickable tab stay put.
            PresentationSource source=PresentationSource.FromVisual(this);
            if(source==null)return;
            var cursor=Forms.Cursor.Position;
            var screen=new Point(cursor.X,cursor.Y);
            var local=PointFromScreen(screen);
            var scene=heroScene==null?null:heroScene.PointerSurface;
            Point? look=scene==null || PresentationSource.FromVisual(scene)==null
                ? (Point?)null : scene.PointFromScreen(screen);
            TrackPointer(local,look);
        }

        void TrackPointer(Point local,Point? heroPoint)
        {
            double now=expressionTime.Elapsed.TotalSeconds;
            targetNear=targetX=targetY=0;
            targetAurora=new Point(.16,.05);
            if(!expanded)
            {
                double x=local.X-Width*.5, y=local.Y-TabHeight*.5;
                double distance=Math.Sqrt(x*x+y*y*1.42);
                targetNear=1-FadeBetween(distance,18,170);
                targetX=Clamp(x/38,-1,1)*targetNear;
                targetY=Clamp(y/45,-1,1)*targetNear;
                bool near=distance<(closeToTab?135:103);
                if(near && !closeToTab)
                {
                    blinkStart=now;
                    nextBlink=now+5.4;
                    alertUntil=now+.62;
                }
                closeToTab=near;
            }
            else
            {
                closeToTab=false;
                if(local.X>=0 && local.X<=Width && local.Y>=0 && local.Y<=Height)
                    targetAurora=new Point(Clamp(local.X/Width,.05,.95),Clamp(local.Y/Height,0,.85));
                if(heroPoint.HasValue)
                {
                    var look=heroPoint.Value;
                    targetX=Clamp((look.X-200)/144,-1,1);
                    targetY=Clamp((look.Y-59)/102,-1,1);
                }
            }
            if((!expanded || heroScene!=null) && now>=nextBlink)
            {
                blinkStart=now;
                nextBlink=now+5.9+.8*Math.Sin(now);
            }
            if(!expressionRendering && WantsFrame(now))
            {
                lastFrame=now;
                expressionRendering=true;
                CompositionTarget.Rendering+=AdvanceExpression;
            }
        }

        bool WantsFrame(double now)
        {
            return (expanded && heroScene!=null && heroScene.IsLoaded) || now-blinkStart<.28 || now<alertUntil
                || Math.Abs(eyeX-targetX)>.004 || Math.Abs(eyeY-targetY)>.004 || Math.Abs(tabNear-targetNear)>.004
                || (auroraPoint-targetAurora).Length>.004;
        }

        void AdvanceExpression(object sender,EventArgs args)
        {
            double now=expressionTime.Elapsed.TotalSeconds;
            double dt=Clamp(now-lastFrame,0,.1);
            if(dt<.002)return;
            lastFrame=now;
            double direct=1-Math.Exp(-18*dt);
            double soft=1-Math.Exp(-7*dt);
            eyeX+=(targetX-eyeX)*direct;
            eyeY+=(targetY-eyeY)*direct;
            tabNear+=(targetNear-tabNear)*direct;
            auroraPoint+=(targetAurora-auroraPoint)*soft;
            double sinceBlink=now-blinkStart;
            double eyelid=1-.86*FadeBetween(sinceBlink,0,.084)*(1-FadeBetween(sinceBlink,.10,.25));
            DrawExpression(now,eyelid);
            if(!WantsFrame(now))StopExpressionFrames();
        }

        void DrawExpression(double now,double eyelid)
        {
            double pulse=now<alertUntil?Math.Sin(Math.PI*Clamp((alertUntil-now)/.90,0,1)):0;
            visorLean.X=6.7*eyeX;
            visorLean.Y=1.6*eyeY;
            eyeLook.X=3.6*eyeX;
            eyeLook.Y=2.4*eyeY;
            eyeSquash.ScaleX=1+.14*tabNear;
            eyeSquash.ScaleY=(1+.12*tabNear)*eyelid;
            eyeLight.Opacity=.34+.42*tabNear+.21*pulse;
            tabAccent.Opacity=.54+.20*tabNear+.24*pulse;
            signalGlow.ScaleX=signalGlow.ScaleY=1+.32*pulse;
            auroraMint.Center=auroraMint.GradientOrigin=auroraPoint;
            auroraViolet.Center=auroraViolet.GradientOrigin=new Point(.97-.25*auroraPoint.X,.29+.40*auroraPoint.Y);
            if(heroScene!=null)heroScene.Pose(now,eyeX,eyeY,eyelid);
        }
    }
}
