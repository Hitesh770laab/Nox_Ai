using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Nox;

namespace Nox
{
    internal sealed partial class Dock
    {
        public void Snapshot(string name,double scale=1.25)
        {
            var el=(FrameworkElement)Content;
            var size=new Size(Width,Height);
            el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
            if(history!=null && page==Chat){ history.ScrollToEnd();el.UpdateLayout(); }
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(Width*scale),(int)Math.Ceiling(Height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(rtb));
            using(var f=File.Create("build/tests/view-"+name+".png"))enc.Save(f);
            Console.WriteLine("{0}  {1} x {2}, body {3} x {4}",name,Width,Height,body.ActualWidth,body.ActualHeight);
        }
        public void Views()
        {
            Snapshot("tab",2);
            ResizeDock(true);expanded=true;
            Go(Chat);Snapshot("chat");
            Go(Agents);Snapshot("agents");editing=Current;Go(Edit);Snapshot("edit");
            Go(Config);Snapshot("settings");
            Go(Arcade);Snapshot("arcade");
            Go(GridGame);Snapshot("grid");Go(Rally);Snapshot("rally");Go(GridGame);Go(Rally);
            Go(Chat);Submit("PC status");Snapshot("status");
            Current.Log.Add(new Turn{Question="How do I choose a laptop power mode?",Answer="Use Silent for basic tasks and Performance for demanding applications.\n\nChoose a mode in Armoury Crate, then check battery life and temperatures."});
            Go(Chat);input.Text="What about games?";Snapshot("history");
            Current.Log.Clear();Current.Draft="";Go(Chat);
            Height=475;panelH=475;
            Go(Chat);Snapshot("small-chat");Go(Agents);Snapshot("small-agents");
            Go(Arcade);Snapshot("small-arcade");
        }
        static void PumpUntil(Func<bool> done)
        {
            Stopwatch t=Stopwatch.StartNew();
            while(!done() && t.ElapsedMilliseconds<45000)
            {
                var frame=new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate {frame.Continue=false;}));
                Dispatcher.PushFrame(frame);Thread.Sleep(12);
            }
            if(!done())throw new Exception("Timed out!");
        }
        public void Flow()
        {
            ResizeDock(true);expanded=true;
            Go(Chat);var first=Current;
            input.Text="What is 6 times 7? Answer in one sentence.";Send();Snapshot("pending");
            if(running==null)throw new Exception("No active job");
            Choose(prefs.Team[1]);input.Text="In one sentence, explain recursion.";Send();
            if(pending.Count!=1)throw new Exception("No second job");
            Choose(prefs.Team[2]);input.Text="What is an RPG?";Send();Cancel(Current);
            if(!input.Text.Contains("RPG") || pending.Count!=1)throw new Exception("Cancelled question lost");
            Go(Agents);Snapshot("queue");
            PumpUntil(()=>running==null && pending.Count==0);
            foreach(var a in prefs.Team.Where(agent=>agent.Log.Count>0))
            {
                var reply=a.Log.Last();Console.WriteLine(a.Name+" replied "+reply.Answer+" - "+reply.Note);
                if(reply.Exclude || !a.Unread)throw new Exception("Generation/unread problem");
            }
            Choose(first);Snapshot("answer");
            string answer=first.Log.Last().Answer;
            if(Current.Unread || !System.Text.RegularExpressions.Regex.IsMatch(answer,@"\b(42|forty[ -]two)\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase))throw new Exception("Answer");
            foreach(int delay in new[]{0,1,5,10,30,50,100,500,0,2,10,20,80,1,1,1,10,50,50,80,120})
            {
                input.Text="Give me a long essay about stars, please.";Send();PumpUntil(()=>running!=null);
                Thread.Sleep(delay);Cancel(Current);PumpUntil(()=>running==null);
                if(first.Log.Last().Note!="Stopped")throw new Exception("Cancel");
            }
            Console.WriteLine("21 near-startup cancellations passed");
            var monitor=new System.Drawing.Rectangle(0,0,1920,1080);
            if(!Desktop.Covers(0,0,1920,1080,monitor) || Desktop.Covers(0,0,1920,1020,monitor) || Desktop.Covers(1920,0,1920,1080,monitor))throw new Exception("Monitor detection");
            foreach(bool codex in new[]{true,false})
                Console.WriteLine((codex?"Codex":"Claude")+" CLI "+(File.Exists(Desktop.AgentBinary(codex))?"detected":"unavailable (optional)"));
            Console.WriteLine("Queue, draft restore, chat, cancellation and screen bounds checks passed");
        }
    }
}
class Check
{
    [STAThread]public static void Main(string[] args)
    {
        var app = new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        try{
            string home=Path.GetFullPath("build/tests/check-"+Guid.NewGuid().ToString("N"));
            var dock=new Nox.Dock(home,Path.GetFullPath("build/Nox/Engine"));
            if(args.Length==0)dock.Views();else dock.Flow();
        }
        catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
        app.Shutdown();
    }
}

