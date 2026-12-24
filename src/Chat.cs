using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Nox
{
    internal sealed partial class Dock
    {
        sealed class Job
        {
            public Agent Agent;
            public string Text;
            public Turn Turn;
            public CancellationTokenSource Stop=new CancellationTokenSource();
        }
        readonly List<Job> pending=new List<Job>();
        Job running;
        TextBox input;
        ScrollViewer history;
        TextBox live;
        Button send;
        TextBlock generating;
        bool closeToEnd=true;

        void FocusInput()
        {
            Dispatcher.BeginInvoke(new Action(delegate {
                if(expanded && page==Chat && input!=null && IsActive)
                { input.Focus();input.CaretIndex=input.Text.Length; }
            }),DispatcherPriority.Input);
        }
        void Choose(Agent agent)
        {
            prefs.Selected=prefs.Team.IndexOf(agent); Save(); Go(Chat);
        }
        void Send()
        {
            if(Current.State!=""){Cancel(Current);return;}
            string question=input.Text.Trim();
            if(question.Length==0){FocusInput();return;}
            Submit(question);
        }
        internal void Submit(string question)
        {
            Agent agent=Current;
            if(agent.State!="" || String.IsNullOrWhiteSpace(question))return;
            var activeWorkspace=ToolsData.Active;
            var workspaceId=ActiveWorkspaceId;
            var turn=new Turn {Question=question,Answer="",WorkspaceId=workspaceId};
            string q=question.ToLowerInvariant().Trim().TrimEnd('?','!');
            bool stats=q=="pc status" || q=="laptop status" || q=="check my laptop" || q=="/status";
            if(!stats && !brain.Ready){Notify("The offline engine is missing. Keep the Engine folder beside NoxDock.exe.");return;}
            agent.SetDraft(workspaceId,"");
            if(stats)
            {
                turn.Answer=Desktop.Status();turn.Exclude=true;turn.Note="Read from Windows";
            }
            else
            {
                var job=new Job{Agent=agent,Turn=turn,Text=LocalAI.Format(agent,question,
                    activeWorkspace==null?null:activeWorkspace.Instructions,workspaceId)};
                pending.Add(job);agent.State="Queued";turn.Note="Generating";
            }
            agent.Log.Add(turn);
            if(agent.Log.Count(t=>t.InWorkspace(workspaceId))>24)agent.Log.RemoveAt(agent.Log.FindIndex(t=>t.InWorkspace(workspaceId)));
            if(agent.Log.Count>160)agent.Log.RemoveAt(0);
            StartNext();
            Go(Chat);
            if(stats) Save();
        }
        void StartNext()
        {
            if(quitting || running!=null || pending.Count==0)return;
            var job=pending[0]; pending.RemoveAt(0); running=job;
            var a=job.Agent;
            a.State="Thinking";
            var turn=job.Turn;
            var token=job.Stop.Token;
            bool low=prefs.LowPower;
            bool limited=false;
            Task.Run(delegate
            {
                string answer=null, note="";
                bool failed=false;
                using(var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(4)))
                using(var both=CancellationTokenSource.CreateLinkedTokenSource(deadline.Token,token))
                try
                {
                    answer=brain.Run(job.Text,low,delegate(string part)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate {
                            if(quitting || running!=job || token.IsCancellationRequested || part.Length==0)return;
                            a.State="Replying";
                            turn.Answer=part;
                            if(page==Chat && Current==a && turn.InWorkspace(ActiveWorkspaceId) && live!=null)
                            {
                                live.Text=part;
                                generating.Text="Replying…";
                                if(closeToEnd)history.ScrollToEnd();
                            }
                        }));
                    },both.Token,out limited);
                    note=limited?"Reply limit reached. Ask me to continue.":"";
                }
                catch(Exception ex)
                {
                    failed=true;
                    answer=deadline.IsCancellationRequested?"This reply took too long. Try a shorter question.":
                        (ex is IOException || ex is ArgumentException)?ex.Message:"Could not run the offline model. Check the Engine folder and available memory.";
                    note="Couldn’t finish";
                }
                Dispatcher.BeginInvoke(new Action(delegate {
                    if(quitting)return;
                    turn.Exclude=failed || token.IsCancellationRequested;
                    turn.Note=token.IsCancellationRequested?"Stopped":note;
                    if(!token.IsCancellationRequested)turn.Answer=answer;
                    else if(String.IsNullOrWhiteSpace(turn.Answer))turn.Answer="Reply stopped.";
                    a.State="";running=null;
                    a.Unread=!token.IsCancellationRequested && (!expanded || page!=Chat || Current!=a || !turn.InWorkspace(ActiveWorkspaceId));
                    if(a.Unread)React(false);
                    job.Stop.Dispose();
                    Save();StartNext();RefreshSignal();
                    if(page==Agents)RefreshAgents();
                    else if(page==Chat && (Current==a || Current.State!="")) Go(Chat);
                    else UpdateNav();
                }));
            });
        }
        void Cancel(Agent a)
        {
            if(running!=null && running.Agent==a)
            {
                running.Stop.Cancel();return;
            }
            var j=pending.Find(job=>job.Agent==a);
            if(j==null)return;
            a.Log.Remove(j.Turn);
            if(String.IsNullOrEmpty(a.GetDraft(j.Turn.WorkspaceId)))a.SetDraft(j.Turn.WorkspaceId,j.Turn.Question);
            a.State="";pending.Remove(j);j.Stop.Dispose();Go(page);
        }
        void StopAll()
        {
            pending.Clear();if(running!=null)running.Stop.Cancel();
        }
        FrameworkElement ChatPage()
        {
            var g=Layout(true,-1,0);
            live=null;generating=null;history=null;closeToEnd=true;
            Agent agent=Current;
            string workspaceId=ActiveWorkspaceId;
            var turns=agent.Log.Where(t=>t.InWorkspace(workspaceId)).ToList();
            if(turns.Count==0)Add(g,Welcome(agent));
            else
            {
                var list=Stack();
                var frame=Layout(true,35,-1);
                var header=Row(Avatar(agent,26),Gap(Label(agent.Name,15,Ink,true),8));
                var clear=ActionBtn("Clear chat",delegate {
                    Confirm("Clear this chat?","Remove the messages in this conversation?",delegate{
                        agent.Log.RemoveAll(t=>t.InWorkspace(workspaceId));Save();Go(Chat);
                    });
                },Clear,Faint,"bin",30);
                clear.IsEnabled=agent.State=="";
                Add(frame,Pair(header,clear));
                foreach(var t in turns)list.Children.Add(TurnView(agent,t));
                history=Add(frame,Scroll(Gap(list,0,0,4,2)),1);
                history.ScrollChanged+=delegate(object sender,ScrollChangedEventArgs args){
                    if(args.VerticalChange!=0 && args.ExtentHeightChange==0)
                        closeToEnd=history.ScrollableHeight-history.VerticalOffset<42;
                };
                var s=history;
                s.Loaded+=delegate{s.ScrollToEnd();};
                Add(g,Gap(frame,0,0,0,10));
            }
            var compose=Layout(true,-1,34);
            compose.Height=85;
            input=Input(agent.GetDraft(workspaceId),ComposerLimit,true);
            input.FontSize=15;
            input.AcceptsTab=false;
            AutomationProperties.SetName(input,"Message "+agent.Name);
            var box=Add(compose,new Grid());
            var placeholder=Add(box,Gap(Label("Message "+agent.Name+"…",15,Faint),2,0,0,0));
            placeholder.VerticalAlignment=VerticalAlignment.Top;
            placeholder.IsHitTestVisible=false;
            placeholder.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            Add(box,input);
            var badge=Row(Avatar(agent,22),Gap(Label(agent.Name,13,Ink,true),7,0,6),Symbol("down",Faint,14));
            var change=ButtonOf(badge,delegate {Go(Agents);},Clear,32,Double.NaN,"Choose an agent");
            change.Padding=new Thickness(4,0,8,0);
            var workspace=ToolsData.Active;
            var project=workspace==null?null:ActionBtn(workspace.Title,delegate{Go(Workspaces);},Clear,Mint,"folder",30);
            if(project!=null)
            {
                project.ToolTip=workspace.Title;
                ((TextBlock)((StackPanel)project.Content).Children[1]).MaxWidth=110;
            }
            var busy=agent.State!="";
            send=ButtonOf(Symbol(busy?"stop":"send",Dark,21),Send,busy?Pink:Mint,34,36,busy?"Stop reply":"Send  ·  Enter");
            var bottom=Pair(Row(change,project),Row(VoiceButton(),send));
            Add(compose,bottom,1);
            var outer=Add(g,Box(compose,ComposerFill,18,0,ComposerEdge),1);
            outer.Padding=new Thickness(13,12,10,10);
            input.GotKeyboardFocus+=delegate{outer.BorderBrush=ColorOf("#487871");};
            input.LostKeyboardFocus+=delegate{outer.BorderBrush=ComposerEdge;};
            var field=input;
            input.TextChanged+=delegate {
                agent.SetDraft(workspaceId,field.Text);placeholder.Visibility=field.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            };
            input.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift)==0)
                {e.Handled=true;if(agent.State=="")Send();}
            };
            return g;
        }
        FrameworkElement Welcome(Agent a)
        {
            var hero=NoxArt.Hero();hero.Height=148;
            heroScene=hero;
            hero.Loaded+=delegate {if(heroScene==hero)SyncPersonality();};
            string title=a.Name=="Nox"?"How can I help?":"Chat with "+a.Name;
            var text=Align(Label(title,25,Ink,true));
            var sub=Align(Label(a.Name=="Nox"?"Your AI assistant runs on this laptop.":a.Role+"   ·   On this laptop",14,Faint));
            var suggestions=Layout(false,-1,-1,-1);
            string[] captions={"PC status","Plan my day","Quiz me"};
            string[] icons={"pulse","calendar","spark"};
            string[] prompts={"/status","Help me plan my day. Ask me about my top priorities first.","Quiz me on general knowledge. Ask one question at a time, then wait for my answer."};
            if(a.Name=="Byte") {captions=new[]{"PC status","Debug code","Teach me"};prompts[1]="Help me debug my code. Ask me for the error first.";prompts[2]="Teach me one useful programming concept with a small example.";}
            if(a.Name=="Echo") {captions=new[]{"PC status","Warm up","Game quiz"};prompts[1]="Help me plan a ten-minute warm-up. Ask me which game I play.";prompts[2]="Quiz me on video games. Ask one question at a time.";}
            for(int i=0;i<3;i++)
            {
                int which=i;
                var color=i==0?Mint:i==1?Lilac:Tints[2];
                var icon=Symbol(icons[i],color,16);
                var btn=ButtonOf(Row(icon,Gap(Label(captions[i],13,Muted,true),7)),delegate{
                    if(!String.IsNullOrWhiteSpace(input.Text)){Notify("Send or clear your draft first.");return;}
                    Submit(which==0?"PC status":prompts[which]);
                },ComposerFill,38,Double.NaN,prompts[i],Edge);
                Add(suggestions,Gap(btn,i==0?0:4,0,i==2?0:4),0,i);
            }
            var intro=Stack(hero,Gap(text,0,9),Gap(sub,0,5),Gap(suggestions,0,29));
            intro.VerticalAlignment=VerticalAlignment.Center;
            if(panelH<570)hero.Height=112;
            if(panelH<490)hero.Height=58;
            return Scroll(intro);
        }
        TextBox MessageText(string s, Brush tint)
        {
            var t=Input(s,0,true); t.IsReadOnly=true; t.Foreground=tint;
            t.IsReadOnlyCaretVisible=false; t.IsTabStop=false;t.Cursor=Cursors.IBeam;
            t.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e){
                if(history!=null){history.ScrollToVerticalOffset(history.VerticalOffset-e.Delta*0.6);e.Handled=true;}
            };
            return t;
        }
        FrameworkElement TurnView(Agent a,Turn turn)
        {
            bool active=turn.Note=="Generating";
            var ask=MessageText(turn.Question,Ink);
            var bubble=Box(ask,ColorOf("#243545"),13,11);
            bubble.MaxWidth=318;
            bubble.HorizontalAlignment=HorizontalAlignment.Right;
            var label=Label(active?a.State+"…":a.Name,12.5,Tints[a.Color],true);
            var response=MessageText(String.IsNullOrEmpty(turn.Answer)?"…":turn.Answer,Ink);
            var copy=Square("copy","Copy response",delegate{try{Clipboard.SetText(turn.Answer);Notify("Copied to clipboard.");}catch(Exception){Notify("Clipboard is busy. Try again.");}},Faint,Clear,28);
            if(active){live=response;generating=label;copy.Visibility=Visibility.Hidden;}
            var meta=Pair(Row(Gap(Dot(Tints[a.Color],6),1,0,6),label),copy);
            var stack=Stack(Gap(bubble,0,10,0,5),meta,Gap(response,0,1,0,7));
            if(!active && !String.IsNullOrEmpty(turn.Note))stack.Children.Add(Label(turn.Note,12,Faint));
            return stack;
        }
        void Confirm(string title,string message,Action yes)
        {
            bool ok=false;dialog=true;
            try {ok=MessageBox.Show(this,message,title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
            finally {dialog=false;SyncPersonality();}
            if(ok)yes();
        }
    }
}
