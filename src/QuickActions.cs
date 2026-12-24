using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace Nox
{
    internal sealed partial class Dock
    {
        internal const int Quick=7, Workspaces=8, Notes=9, Library=10, WorkspaceEdit=11,
            NoteEdit=12, ReminderEdit=13, LibraryEdit=14, Handoff=15, OpenTarget=16;
        const int QuickKeyId=103, SelectionKeyId=104, VoiceKeyId=105;
        bool quickKeyRegistered, selectionKeyRegistered, voiceKeyRegistered;
        Workspace workspaceEdit;
        string quickQuery="";
        List<QuickChoice> installedApps;
        int lastMainPage=Chat;
        Organizer ToolsData {get{return prefs.Organizer;}}
        string ActiveWorkspaceId {get{return ToolsData.ActiveWorkspace;}}

        void RegisterTools()
        {
            quickKeyRegistered=Desktop.RegisterHotKey(hwnd,QuickKeyId,0x4003,0x4B);
            selectionKeyRegistered=Desktop.RegisterHotKey(hwnd,SelectionKeyId,0x4003,0x58);
            SetVoiceKey();
            serviceTimer.Tick+=delegate{TickTools();};
            serviceTimer.Start();
        }

        void CloseTools()
        {
            serviceTimer.Stop();
            EndGameSession(DateTime.UtcNow,false);
            CancelVoice();
            if(quickKeyRegistered)Desktop.UnregisterHotKey(hwnd,QuickKeyId);
            if(selectionKeyRegistered)Desktop.UnregisterHotKey(hwnd,SelectionKeyId);
            if(voiceKeyRegistered)Desktop.UnregisterHotKey(hwnd,VoiceKeyId);
        }

        bool ToolsHotkey(int key)
        {
            switch(key)
            {
                case QuickKeyId:
                    if(!CanInterrupt())return true;
                    if(expanded && page==Quick)Go(lastMainPage);else OpenQuick();
                    return true;
                case SelectionKeyId:
                    if(CanInterrupt()) AskSelection();
                    return true;
                case VoiceKeyId:
                    if(CanInterrupt() && Desktop.KeyHeld(0x56))StartVoice(true);
                    return true;
                default: return false;
            }
        }

        bool CanInterrupt()
        {
            return !quitting && !dialog && (!prefs.HideForGames || !Desktop.FullScreen(hwnd)) &&
                (!expanded || (page!=GridGame && page!=Rally));
        }

        void OpenQuick()
        {
            quickQuery="";
            Open();
            Go(Quick);
        }

        sealed class QuickChoice
        {
            public string Title,Detail,Icon,Keywords;
            public Action Run;
        }

        List<QuickChoice> Choices()
        {
            var items=new List<QuickChoice>();
            Action<string,string,string,string,Action> add=(name,detail,icon,words,run)=>
                items.Add(new QuickChoice {Title=name,Detail=detail,Icon=icon,Keywords=words,Run=run});
            var workspace=ToolsData.Active;
            add("Workspaces",workspace==null?"Choose a project, folder and assistant":workspace.Title,"folder","project agent manage",delegate{Go(Workspaces);});
            add("Notes and reminders","Quick notes, checklists and timers","calendar","todo tasks alarm timer",delegate{Go(Notes);});
            add("PC game library","Launch a PC game and see your playtime","Arcade","gaming games launch",delegate{Go(Library);});
            add("Ask about selected text",selectionKeyRegistered?"Ctrl + Alt + X in the source app":"Use the text selected in your previous window","quote","selection clipboard explain summarize",AskSelection);
            add("Paste clipboard to chat","Add copied text as a draft","quote","paste clipboard copy selection",PasteExplicitClipboard);
            add("Open an app or folder","Choose a Windows shortcut, program or folder","launch","explorer desktop launch app folder file",delegate{Go(OpenTarget);});
            add("Start a 5-minute timer","Get a reminder in five minutes","clock","alarm break quick timer",delegate{QuickTimer(5);});
            add("Start a 25-minute timer","Get a reminder in 25 minutes","clock","alarm focus pomodoro timer",delegate{QuickTimer(25);});
            add("New reminder","Choose a time and write a reminder","clock","set timer schedule alarm",delegate{Go(ReminderEdit);});
            add("New note","Capture a thought or make a checklist","edit","write note todo",delegate{EditNote(null);});
            add("PC status","Check battery, memory and free space","pulse","laptop battery ram storage",delegate{Go(Chat);Submit("PC status");});
            add("Open Codex","Start its terminal in the current workspace","terminal","coding terminal claude handoff",delegate{Launch(true);});
            add("Open Claude","Start its terminal in the current workspace","claude","coding terminal claude handoff",delegate{Launch(false);});
            add("Hand off a task","Review what Codex or Claude will receive","send","external agent forward prompt handoff codex claude",delegate{BeginHandoff(null);});
            add("Pulse Grid","Open or resume Four-in-a-row","Arcade","play arcade game resume grid",delegate{Go(GridGame);});
            add("Orbit Rally","Open or resume the paddle duel","Arcade","play arcade game resume rally",delegate{Go(Rally);});
            foreach(var agent in prefs.Team)
            {
                var choice=agent;
                add("Chat with "+choice.Name,choice.Role,"Chat","agent switch",delegate{Choose(choice);});
            }
            foreach(var project in ToolsData.Workspaces)
            {
                var choice=project;
                add("Switch to "+choice.Title,choice.Folder,"folder","workspace project folder",delegate{ActivateWorkspace(choice);});
            }
            foreach(var game in ToolsData.Games)
            {
                var choice=game;
                add("Play "+choice.Title,"Launch from your PC game library","Arcade","pc games play launch",delegate{LaunchGame(choice);});
            }
            foreach(var known in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.MyPictures})
            {
                string folder=Environment.GetFolderPath(known);
                if(Directory.Exists(folder))
                    add("Open "+Path.GetFileName(folder),"Windows folder","folder","files explorer directory",delegate{OpenPath(folder);});
            }
            return items;
        }

        List<QuickChoice> FindInstalledApps()
        {
            if(installedApps!=null)return installedApps;
            installedApps=new List<QuickChoice>();
            var names=new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            foreach(var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)})
            {
                if(!Directory.Exists(root))continue;
                try
                {
                    foreach(var path in Directory.EnumerateFiles(root,"*.lnk",SearchOption.AllDirectories).Take(350))
                    {
                        string name=Path.GetFileNameWithoutExtension(path);
                        if(name.StartsWith("Uninstall",StringComparison.OrdinalIgnoreCase) || !names.Add(name))continue;
                        string launcher=path;
                        installedApps.Add(new QuickChoice{Title=name, Detail="Windows app",Icon="launch",
                            Keywords="program start menu app",Run=delegate{OpenPath(launcher);}});
                    }
                }
                catch(IOException){}
                catch(UnauthorizedAccessException){}
            }
            return installedApps;
        }

        FrameworkElement QuickPage()
        {
            var input=Input(quickQuery,100);
            input.FontSize=17;
            AutomationProperties.SetName(input,"Search quick actions");
            var list=Stack();
            var results=Scroll(list);
            var items=Choices();
            var visible=new List<QuickChoice>();
            Action render=delegate {
                quickQuery=input.Text;
                var terms=quickQuery.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
                var source=quickQuery.Trim().Length<2?items:items.Concat(FindInstalledApps());
                visible=source.Where(item=>terms.All(word=>(item.Title+" "+item.Detail+" "+item.Keywords)
                    .IndexOf(word,StringComparison.CurrentCultureIgnoreCase)>=0))
                    .OrderByDescending(item=>terms.Length>0 && item.Title.StartsWith(quickQuery.Trim(),StringComparison.CurrentCultureIgnoreCase))
                    .Take(40).ToList();
                list.Children.Clear();
                foreach(var item in visible)
                {
                    var row=Layout(false,31,-1,18);
                    Add(row,Symbol(item.Icon,Mint,17));
                    Add(row,Stack(Label(item.Title,14,Ink,true),Gap(Label(item.Detail,12,Faint),0,3)),0,1);
                    Add(row,Symbol("right",Faint,13),0,2);
                    var button=ButtonOf(row,item.Run,ComposerFill,51,Double.NaN,item.Title,Edge);
                    button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    button.Padding=new Thickness(11,0,9,0);
                    list.Children.Add(Gap(button,0,0,0,6));
                }
                if(visible.Count==0)list.Children.Add(Gap(Wrap("No matching actions."),6,14));
                results.ScrollToTop();
            };
            input.TextChanged+=delegate{render();};
            input.PreviewKeyDown+=delegate(object sender,KeyEventArgs args){
                if(args.Key==Key.Enter && visible.Count>0){args.Handled=true;visible[0].Run();}
                if(args.Key==Key.Down && visible.Count>0){args.Handled=true;list.Children[0].Focus();}
            };
            input.Loaded+=delegate{Dispatcher.BeginInvoke(new Action(delegate{if(page==Quick){input.Focus();input.CaretIndex=input.Text.Length;}}),DispatcherPriority.Input);};
            render();
            var prompt=new Grid();
            var hint=Add(prompt,Label("Search actions, apps and games…",16,Faint));
            hint.IsHitTestVisible=false;
            Add(prompt,input);
            Action updateHint=delegate{hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Hidden;};
            input.TextChanged+=delegate{updateHint();};
            updateHint();
            var header=Stack(ToolHeading("Quick actions",delegate{Go(lastMainPage);},
                quickKeyRegistered?Label("Ctrl + Alt + K",12,Mint):null),
                Gap(Box(prompt,ComposerFill,12,11,ComposerEdge),0,10,0,10));
            var view=Layout(true,0,-1);
            Add(view,header);
            Add(view,results,1);
            return view;
        }

        FrameworkElement ToolHeading(string title,Action back,FrameworkElement action=null)
        {
            var left=Row(Square("back","Back",back),Gap(Label(title,19,Ink,true),6));
            return action==null?(FrameworkElement)left:Pair(left,action);
        }

        FrameworkElement ToolCard(FrameworkElement content)
        {
            return Gap(Box(content,ComposerFill,13,11,Edge),0,0,0,8);
        }

        FrameworkElement OpenTargetPage()
        {
            var content=Stack(ToolHeading("Open in Windows",delegate{Go(Quick);}),
                Gap(ActionBtn("Choose an app or shortcut",delegate{
                    var file=PickFile("Open a program or Windows shortcut","Programs and shortcuts|*.exe;*.lnk;*.url",null);
                    if(file!=null && IsLaunchFile(file))OpenPath(file);
                },MintWell,Mint,"launch",43),0,12),
                Gap(ActionBtn("Choose a folder",delegate{
                    string folder=ChooseFolder(ToolsData.Active==null?null:ToolsData.Active.Folder);
                    if(folder!=null)OpenPath(folder);
                },Shade,Ink,"folder",43),0,9));
            if(ToolsData.Active!=null)
                content.Children.Add(Gap(ActionBtn("Open "+ToolsData.Active.Title,delegate{OpenPath(ToolsData.Active.Folder);},Shade,Ink,"folder",43),0,9));
            return Scroll(content);
        }

        static bool IsLaunchFile(string path)
        {
            var extension=Path.GetExtension(path);
            return extension.Equals(".exe",StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".lnk",StringComparison.OrdinalIgnoreCase) || extension.Equals(".url",StringComparison.OrdinalIgnoreCase);
        }

        void OpenPath(string path)
        {
            if(!Directory.Exists(path) && !File.Exists(path)){Notify("That item is no longer available.");return;}
            try
            {
                using(var process=Process.Start(new ProcessStartInfo {FileName=path,UseShellExecute=true})){}
                Tuck();
            }
            catch(Exception){Notify("Windows couldn’t open that item.");}
        }

        string PickFile(string title,string filter,string folder)
        {
            dialog=true;
            try
            {
                var picker=new Microsoft.Win32.OpenFileDialog {
                    Title=title,Filter=filter,CheckFileExists=true,
                    InitialDirectory=Directory.Exists(folder)?folder:Environment.GetFolderPath(Environment.SpecialFolder.Programs)
                };
                return picker.ShowDialog(this)==true?picker.FileName:null;
            }
            finally {dialog=false;Activate();SyncPersonality();}
        }

        string ChooseFolder(string folder)
        {
            dialog=true;
            try
            {
                using(var picker=new Forms.FolderBrowserDialog {
                    Description="Choose a folder",
                    SelectedPath=Directory.Exists(folder)?folder:Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
                })
                    return picker.ShowDialog(new WindowOwner(hwnd))==Forms.DialogResult.OK?picker.SelectedPath:null;
            }
            finally {dialog=false;Activate();SyncPersonality();}
        }

        Button SelectFolder(string folder,Action<string> changed)
        {
            var line=Layout(false,24,-1,18);
            Add(line,Align(Symbol("folder",Mint,16),HorizontalAlignment.Left));
            Add(line,Label(String.IsNullOrEmpty(folder)?"Choose folder":folder,13,Ink),0,1);
            Add(line,Symbol("right",Faint,14),0,2);
            var btn=ButtonOf(line,delegate{
                    string chosen=ChooseFolder(folder);
                    if(chosen!=null)changed(chosen);
                },ComposerFill,41,Double.NaN,"Choose folder",Edge);
            btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            btn.Padding=new Thickness(10,0,10,0);
            return btn;
        }

        void BackFromTool()
        {
            switch(page)
            {
                case WorkspaceEdit: Go(Workspaces);break;
                case NoteEdit: case ReminderEdit: Go(Notes);break;
                case LibraryEdit: Go(Library);break;
                case Handoff: case Workspaces: case Notes: case Library: case OpenTarget: Go(Quick);break;
                case Quick: Go(lastMainPage);break;
                default: Tuck();break;
            }
        }
    }
}
