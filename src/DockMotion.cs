using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Nox
{
    internal sealed partial class Dock
    {
        const double TabWidth=102, TabHeight=26;

        readonly RectangleGeometry panelOutline=new RectangleGeometry();
        readonly RectangleGeometry panelClip=new RectangleGeometry();
        readonly SolidColorBrush panelFill=new SolidColorBrush();
        readonly SolidColorBrush panelEdge=new SolidColorBrush();
        readonly ScaleTransform panelScale=new ScaleTransform();
        readonly TranslateTransform panelLift=new TranslateTransform();
        readonly TransformGroup panelTransform=new TransformGroup();
        readonly Stopwatch motionTime=new Stopwatch();
        DockSurface panelSurface;
        bool panelSized, animating;
        double progress, velocity, startProgress, startVelocity, targetProgress;

        void BuildMotion(Grid root)
        {
            panelSurface=Add(root,new DockSurface(panelOutline,panelFill,new Pen(panelEdge,1)));
            panelContent=Add(root,new Grid { Clip=panelClip });
            panelTransform.Children.Add(panelScale);
            panelTransform.Children.Add(panelLift);
        }

        void SizeDockHost(bool large)
        {
            panelSized=large;
            var usable=SystemParameters.WorkArea;
            panelW=Math.Min(460,Math.Max(TabWidth,SystemParameters.PrimaryScreenWidth-10));
            panelH=Math.Min(612,Math.Max(TabHeight,usable.Height-8));
            Width=large?panelW:TabWidth;
            Height=large?panelH:TabHeight;
            Left=(SystemParameters.PrimaryScreenWidth-Width)/2;
            Top=0;
        }

        void ResizeDock(bool large)
        {
            StopDockMotion();
            progress=targetProgress=large?1:0;
            velocity=0;
            SizeDockHost(large);
            DrawDock();
        }

        void RefreshDockBounds()
        {
            if(quitting)return;
            if(animating && !SystemParameters.ClientAreaAnimation)
            {
                ResizeDock(expanded);
                return;
            }
            SizeDockHost(panelSized);
            DrawDock();
        }

        void PreparePanel()
        {
            if(panelSized)return;
            SizeDockHost(true);
            DrawDock();
        }

        void AnimateDock(bool open)
        {
            double destination=open?1:0;
            if(!SystemParameters.ClientAreaAnimation || (!animating && progress==destination))
            {
                ResizeDock(open);
                return;
            }
            if(animating && targetProgress==destination)return;

            // Start from the last rendered frame. Keeping its velocity makes
            // rapid reversals continuous instead of restarting the opening pose.
            startProgress=progress;
            startVelocity=velocity;
            targetProgress=destination;
            motionTime.Restart();
            if(!animating)
            {
                animating=true;
                CompositionTarget.Rendering+=AdvanceDock;
            }
            DrawDock();
        }

        void AdvanceDock(object sender,EventArgs args)
        {
            double seconds=motionTime.Elapsed.TotalSeconds;
            double frequency=targetProgress==1?25:30;
            double distance=startProgress-targetProgress;
            double rate=startVelocity+frequency*distance;
            double decay=Math.Exp(-frequency*seconds);
            double offset=(distance+rate*seconds)*decay;
            progress=targetProgress+offset;
            velocity=(rate-frequency*(distance+rate*seconds))*decay;

            // A critically damped spring reaches the target without a bounce.
            // Clamp only if a reversal close to an endpoint carries past it.
            if(progress<0 || progress>1)
            {
                progress=Math.Max(0,Math.Min(1,progress));
                velocity=0;
            }
            if(Math.Abs(progress-targetProgress)<.0007 && Math.Abs(velocity)<.035)
            {
                ResizeDock(targetProgress==1);
                return;
            }
            DrawDock();
        }

        void StopDockMotion()
        {
            if(!animating)return;
            CompositionTarget.Rendering-=AdvanceDock;
            motionTime.Reset();
            animating=false;
        }

        static double FadeBetween(double value,double from,double to)
        {
            double t=Math.Max(0,Math.Min(1,(value-from)/(to-from)));
            return t*t*(3-2*t);
        }

        void DrawDock()
        {
            double radius=17+8*progress;
            double width=TabWidth+(panelW-TabWidth)*progress;
            double height=TabHeight+(panelH-TabHeight)*progress;
            double left=(Width-width)/2;
            panelOutline.Rect=new Rect(left+.5,-radius,width-1,height+radius-.5);
            panelOutline.RadiusX=panelOutline.RadiusY=radius;
            panelClip.Rect=panelOutline.Rect;
            panelClip.RadiusX=panelClip.RadiusY=radius;
            panelFill.Color=Color.FromRgb((byte)Math.Round(11+3*progress),(byte)Math.Round(18+1*progress),
                (byte)Math.Round(33-3*progress));
            panelEdge.Color=Color.FromRgb((byte)Math.Round(50+22*progress),(byte)Math.Round(58+24*progress),
                (byte)Math.Round(76+45*progress));

            // Only the mask, transforms and opacity change during the animation.
            // Keep text at its final layout size to avoid reflow on every frame.
            double content=FadeBetween(progress,.13,.86);
            shell.Opacity=content;
            panelScale.ScaleX=panelScale.ScaleY=.965+.035*progress;
            panelLift.Y=-9*(1-progress);
            panelContent.Visibility=panelSized?Visibility.Visible:Visibility.Collapsed;
            panelContent.IsHitTestVisible=expanded && content>.83;
            panelSurface.Visibility=panelSized?Visibility.Visible:Visibility.Collapsed;
            double tabOpacity=1-FadeBetween(progress,.035,.42);
            docklet.Opacity=tabOpacity;
            docklet.Visibility=tabOpacity>0?Visibility.Visible:Visibility.Collapsed;
            docklet.IsHitTestVisible=!expanded && tabOpacity>.4;
        }

        sealed class DockSurface : FrameworkElement
        {
            readonly Geometry outline;
            readonly Brush fill;
            readonly Pen edge;

            public DockSurface(Geometry outline,Brush fill,Pen edge)
            {
                this.outline=outline;
                this.fill=fill;
                this.edge=edge;
                IsHitTestVisible=false;
            }

            protected override void OnRender(DrawingContext context)
            {
                context.DrawGeometry(fill,edge,outline);
            }
        }
    }
}
