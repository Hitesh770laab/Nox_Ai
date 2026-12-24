using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace Nox
{
    internal sealed partial class Dock
    {
        ScrollViewer agentList;
        void RefreshAgents()
        {
            double offset=agentList==null?0:agentList.VerticalOffset;
            body.Content=AgentsPage();
            agentList.ScrollToVerticalOffset(offset);
            UpdateNav();RefreshSignal();
        }
        FrameworkElement AgentsPage()
        {
            var add=ActionBtn("New agent",delegate {
                if(prefs.Team.Count>=12){ Notify("You can have up to 12 profiles.");return;}
                editing=null;Go(Edit);
            },MintWell,Mint,"plus",34);
            var title=Pair(Label("Local agents",19,Ink,true),Row(
                Square("folder","Workspaces",delegate{Go(Workspaces);},Mint),
                Gap(add,4)));
            var profiles=Stack();
            foreach(var a in prefs.Team)
            {
                var agent=a;
                bool selected=Current==a, busy=a.State!="";
                var info=Stack(
                    Row(Label(a.Name,15,Ink,true),selected?Gap(Symbol("tick",Mint,15),6):null,a.Unread?Gap(Dot(Lilac),7):null),
                    Gap(Label(busy?a.State+"…":a.Role,12.5,busy?Mint:Faint),0,2));
                info.VerticalAlignment=VerticalAlignment.Center;
                var detail=Layout(false,52,-1);
                Add(detail,Align(Avatar(a,38),HorizontalAlignment.Left));
                Add(detail,info,0,1);
                var talk=ButtonOf(detail,delegate{Choose(agent);},Clear,66,Double.NaN,"Chat with "+a.Name);
                talk.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                talk.Padding=new Thickness(12,0,0,0);
                var option=busy?Square("stop","Stop "+a.Name,delegate{Cancel(agent);},Pink):
                    Square("edit","Edit "+a.Name,delegate{editing=agent;Go(Edit);},Faint);
                var row=Pair(talk,Gap(option,3,0,11));
                var card=Box(row,selected?ColorOf("#17282E"):Shade,14,0,selected?ColorOf("#315953"):Edge);
                profiles.Children.Add(Gap(card,0,0,0,8));
            }
            agentList=Scroll(profiles);
            var apps=Layout(false,-1,-1);
            Add(apps,Gap(AppButton(true),0,0,5));
            Add(apps,Gap(AppButton(false),5),0,1);
            var external=Stack(Gap(Label("External agents",16,Ink,true),0,10),
                Gap(apps,0,10),Gap(Pair(Wrap("Opens in a separate terminal.",12,Faint),
                    ActionBtn("Hand off task",delegate{BeginHandoff(null);},Clear,Mint,"send",32)),0,5));
            var panel=Layout(true,0,-1,0);
            Add(panel,Stack(title,Gap(Label("Each profile has its own instructions and chat.",13,Faint),0,5,0,15)));
            Add(panel,agentList,1);Add(panel,external,2);
            if(panelH<505)
            {
                panel.Height=410;return Scroll(panel);
            }
            return panel;
        }
        FrameworkElement AppButton(bool codex)
        {
            string title=codex?"Codex":"Claude";
            var left=Row(Symbol(codex?"terminal":"claude",codex?Mint:Tints[2],22),Gap(Label(title,14,Ink,true),10));
            var btn=ButtonOf(Pair(left,Symbol("launch",Faint,17)),delegate{Launch(codex);},Shade,54,Double.NaN,"Open "+title+" CLI",Edge);
            btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            btn.Padding=new Thickness(15,0,14,0);return btn;
        }
        void Launch(bool codex,string task=null)
        {
            var exe=Desktop.AgentBinary(codex);
            if(!File.Exists(exe)){Notify("The "+(codex?"Codex":"Claude")+" CLI wasn’t found in its installation folder.");return;}
            try
            {
                string folder=TerminalFolder();
                if(ToolsData.Active==null && String.IsNullOrEmpty(prefs.Project))
                {
                    Directory.CreateDirectory(folder);
                }
                if(!Directory.Exists(folder)){Notify("Choose a valid project folder in Settings.");return;}
                var start=new ProcessStartInfo {FileName=exe,WorkingDirectory=folder,UseShellExecute=true,WindowStyle=ProcessWindowStyle.Normal};
                if(task!=null)start.Arguments="-- "+QuoteNativeArgument(task);
                using(var proc=Process.Start(start)){}
                Tuck();
            }
            catch(Exception e){Notify("Couldn’t start this agent. "+e.Message);}
        }
        FrameworkElement Editor()
        {
            var a=editing;
            int tint=a==null?(prefs.Team.Count%5):a.Color;
            var name=Input(a==null?"":a.Name,20);
            var role=Input(a==null?"":a.Role,38);
            var prompt=Input(a==null?"":a.Prompt,600,true);
            var title=Row(Square("back","Back to agents",delegate{Go(Agents);}),Gap(Label(a==null?"New agent":"Edit agent",19,Ink,true),5));
            var palette=Row();
            Action paint=delegate {
                for(int j=0;j<palette.Children.Count;j++)
                {
                    var btn=(Button)palette.Children[j];
                    btn.Background=Wells[j];
                    btn.Content=j==tint?(FrameworkElement)Symbol("tick",Tints[j],19):Dot(Tints[j],11);
                }
            };
            for(int i=0;i<5;i++)
            {
                int choice=i;
                var b=ButtonOf(null,delegate{tint=choice;paint();},Wells[i],32,36,new[]{"Mint","Violet","Peach","Sky","Rose"}[i]);
                palette.Children.Add(Gap(b,0,0,7));
            }
            paint();
            var save=ActionBtn(a==null?"Create agent":"Save changes",delegate {
                string n=name.Text.Trim(),r=role.Text.Trim(),p=prompt.Text.Trim();
                if(n=="" || p==""){ Notify("Give your agent a name and instructions.");return; }
                if(prefs.Team.Exists(other=>other!=a && String.Equals(n,other.Name,StringComparison.OrdinalIgnoreCase)))
                    {Notify("An agent with this name already exists.");return;}
                var edit=a??new Agent();
                edit.Name=n;edit.Color=tint;edit.Role=r==""?"Custom assistant":r;edit.Prompt=p;
                if(a==null)prefs.Team.Add(edit);
                prefs.Selected=prefs.Team.IndexOf(edit);editing=null;Go(Agents);Save();
                if(a==null)agentList.ScrollToEnd();
            },Mint,Dark,"tick",40);
            var buttons=Layout(false,-1,0);
            if(a!=null && prefs.Team.Count>1)
            {
                Add(buttons,Align(ActionBtn("Delete",delegate{
                    Confirm("Delete agent?","Remove "+a.Name+" and its chat history?",delegate{
                        var old=Current;prefs.Team.Remove(a);prefs.Selected=Math.Max(0,prefs.Team.IndexOf(old));editing=null;Go(Agents);Save();
                    });
                },Clear,Pink,"bin",40),HorizontalAlignment.Left));
            }
            Add(buttons,save,0,1);
            return Scroll(Stack(title,Field("Name",name,39),Field("Short description",role,39),
                Field("Instructions for this agent",prompt,102),Gap(Label("Profile color",13,Muted,true),0,13,0,7),
                palette,Gap(buttons,0,18)));
        }
        FrameworkElement Field(string label,TextBox input,double height)
        {
            AutomationProperties.SetName(input,label);
            var outer=Box(input,Shade,10,0,Edge);
            outer.Height=height;outer.Padding=new Thickness(11,8,11,8);
            input.GotKeyboardFocus+=delegate{outer.BorderBrush=Mint;};
            input.LostKeyboardFocus+=delegate{outer.BorderBrush=Edge;};
            return Stack(Gap(Label(label,13,Muted,true),0,13,0,6),outer);
        }
        FrameworkElement SettingsPage()
        {
            var title=Pair(Label("Settings",19,Ink,true),ActionBtn("Done",delegate {Go(Chat);},MintWell,Mint,null,32));
            var shortcutRow=Pair(Label("Show or hide Nox",14,Ink,true),Box(Label(shortcut,12.5,Mint,true),MintWell,8,7));
            var toggleGame=Switch("Hide in full screen","Automatically tuck away while you play.",prefs.HideForGames,delegate(bool v){prefs.HideForGames=v;});
            var togglePower=Switch("Low CPU mode","Use 2 threads for replies instead of 6.",prefs.LowPower,delegate(bool v){prefs.LowPower=v;});
            var toggleSave=Switch("Remember chats","Save up to 24 turns per agent on this PC.",prefs.Remember,delegate(bool v){prefs.Remember=v;});
            var quiet=Switch("Quiet mode","Pause mascot motion and celebrations.",ToolsData.Quiet,delegate(bool v){ToolsData.Quiet=v;});
            var speech=Switch("Push-to-talk",ToolsData.SpeechEnabled && voiceKeyRegistered?
                "Hold Ctrl + Alt + V or the mic button.":"Enable local dictation from the chat mic.",ToolsData.SpeechEnabled,
                delegate(bool v){ToolsData.SpeechEnabled=v;SetVoiceKey();});
            var gameSummary=Switch("PC game summaries","Show playtime when a tracked game closes.",ToolsData.GameSummary,delegate(bool v){ToolsData.GameSummary=v;});
            var project=Label(String.IsNullOrEmpty(prefs.Project)?"Nox workspace":prefs.Project,12.5,Faint);
            project.ToolTip=prefs.Project??Path.Combine(home,"Workspace");
            var folder=Pair(Stack(Label("Codex & Claude folder",14,Ink,true),Gap(project,0,3)),
                Row(ActionBtn("Choose",PickFolder,Shade,Ink,null,34),
                String.IsNullOrEmpty(prefs.Project)?null:Square("close","Reset to Nox workspace",delegate{prefs.Project=null;Save();Go(Config);})));
            var quit=ActionBtn("Quit Nox",Quit,Clear,Pink,"power");
            var foot=Pair(Stack(Label("Qwen 2.5  ·  1.5B",13,Muted,true),Gap(Label("CPU  /  llama.cpp  /  v1.2",12,Faint),0,2)),quit);
            var content=Stack(title,Gap(shortcutRow,0,14,0,8),toggleGame,togglePower,toggleSave,quiet,speech,gameSummary,Gap(folder,0,15,0,17),
                Gap(Wrap(prefs.Remember?"Chats are protected by your Windows account. Turning this off removes saved history.":"Chat history clears when you quit. Agent profiles and preferences stay on this PC.",12.5,Faint),0,0,0,16),foot);
            return Scroll(content);
        }
        void PickFolder()
        {
            dialog=true;
            try
            {
                using(var d=new Forms.FolderBrowserDialog { Description="Choose the starting folder for the Codex and Claude terminals.",SelectedPath=prefs.Project??Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) })
                {
                    if(d.ShowDialog(new WindowOwner(hwnd))==Forms.DialogResult.OK)
                    {prefs.Project=d.SelectedPath;Save();Go(Config);}
                }
            }
            finally {dialog=false;Activate();SyncPersonality();}
        }
        FrameworkElement Switch(string title,string desc,bool initial,Action<bool> setter)
        {
            var knob=Dot(initial?Dark:Faint,16);
            var track=Box(knob,initial?Mint:Edge,12,4);
            track.Width=43;track.Height=24;
            knob.HorizontalAlignment=initial?HorizontalAlignment.Right:HorizontalAlignment.Left;
            var lines=Stack(Label(title,14,Ink,true),Gap(Label(desc,12.5,Faint),0,3));
            var toggle=ButtonOf(Pair(lines,track),delegate{
                initial=!initial;setter(initial);Save();
                Go(Config);
            },Clear,61,Double.NaN,title+" · "+(initial?"On":"Off"));
            toggle.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            return toggle;
        }
        FrameworkElement ArcadePage()
        {
            var intro=Stack(Pair(Label("Play against Nox",20,Ink,true),ActionBtn("PC games",delegate{Go(Library);},MintWell,Mint,"launch",33)),
                Gap(Label("Best streaks   ·   Grid "+ToolsData.GridBest+"   /   Rally "+ToolsData.RallyBest,12.5,Faint),0,6,0,17));
            return Scroll(Stack(intro,Tile(0),Gap(Tile(1),0,14),
                Gap(Row(Symbol("lock",Faint,14),Gap(Label("Games pause when the dock closes.",12.5,Faint),7)),0,16)));
        }
        FrameworkElement Tile(int i)
        {
            var art=NoxArt.GameArt(i);art.Width=148;art.Height=114;
            string title=i==0?"Pulse Grid":"Orbit Rally";
            string desc=i==0?"Line up four to win.":"Defend your goal. First to five.";
            var play=Row(Label("Play",14,i==0?Mint:Lilac,true),Gap(Symbol("right",i==0?Mint:Lilac,16),4));
            var copy=Stack(Label(title,18,Ink,true),Gap(Label(desc,13,Muted),0,5,0,18),play);
            copy.VerticalAlignment=VerticalAlignment.Center;
            var card=Layout(false,-1,156);
            Add(card,Gap(copy,18,0,0));Add(card,art,0,1);
            var fill=new LinearGradientBrush(((SolidColorBrush)Shade).Color,((SolidColorBrush)Wells[i]).Color,18);
            var button=ButtonOf(card,delegate {Go(i==0?GridGame:Rally);},fill,148,Double.NaN,"Play "+title,Edge);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            return button;
        }
        FrameworkElement GamePage()
        {
            bool grid=page==GridGame;
            var container=Layout(true,37,-1);
            var bar=Row(Square("back","Back to Arcade",delegate{Go(Arcade);}),Gap(Label(grid?"Pulse Grid":"Orbit Rally",17,Ink,true),5));
            Add(container,Gap(bar,0,0,0,5));
            if(grid)
            {
                if(gridGame==null)
                {
                    gridGame=new PulseGrid();
                    gridGame.RoundFinished+=won=>RecordArcadeResult(true,won);
                }
                Detach(gridGame);Add(container,gridGame,1);
            }
            else
            {
                if(rallyGame==null)
                {
                    rallyGame=new OrbitRally();
                    rallyGame.MatchFinished+=won=>RecordArcadeResult(false,won);
                }
                Detach(rallyGame);Add(container,rallyGame,1);
            }
            return container;
        }
        static void Detach(FrameworkElement el)
        {
            var panel=el.Parent as Panel;if(panel!=null)panel.Children.Remove(el);
        }
        sealed class WindowOwner : Forms.IWin32Window
        {
            public IntPtr Handle { get; private set; }
            public WindowOwner(IntPtr value) { Handle=value; }
        }
    }
}
