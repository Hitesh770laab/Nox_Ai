using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Nox Dock")]
[assembly: AssemblyProduct("Nox Dock")]
[assembly: AssemblyDescription("Local assistant and arcade for Windows")]
[assembly: AssemblyVersion("1.2.0.0")]

namespace Nox
{
    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            bool first;
            using (var wake = new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\NoxDock.Show.v1",out first))
            {
                if (!first) { wake.Set(); return; }
                var app = new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                try
                {
                    var win=new Dock();
                    app.MainWindow=win;
                    win.Start(wake);
                    app.Run();
                }
                catch (Exception e)
                {
                    MessageBox.Show("Nox could not continue.\n\n" + e.GetBaseException().Message,"Nox Dock",MessageBoxButton.OK,MessageBoxImage.Warning);
                }
            }
        }
    }

    internal static class Desktop
    {
        [StructLayout(LayoutKind.Sequential)] internal struct RectI { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] internal struct Pt { public int X, Y; }
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint vk);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        internal static bool KeyHeld(int key) {return (GetAsyncKeyState(key)&0x8000)!=0;}
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr hwnd,int slot);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr hwnd,int slot,int value);
        public static void CanActivate(IntPtr hwnd,bool enabled)
        {
            const int flag=0x08000000; // WS_EX_NOACTIVATE
            int style=GetStyle(hwnd,-20);
            SetStyle(hwnd,-20,enabled?style&~flag:style|flag);
        }
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out RectI rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd,ref Pt p);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name,int capacity);

        public static bool Covers(int x,int y,int width,int height,System.Drawing.Rectangle screen)
        {
            return x<=screen.Left+2 && y<=screen.Top+2 && x+width>=screen.Right-2 && y+height>=screen.Bottom-2;
        }
        public static bool FullScreen(IntPtr self)
        {
            IntPtr fg=GetForegroundWindow();
            if(fg==IntPtr.Zero || fg==self || fg==GetShellWindow() || IsIconic(fg)) return false;
            var name=new StringBuilder(128); GetClassName(fg,name,128);
            switch(name.ToString()) { case "Progman":case "WorkerW":case "Shell_TrayWnd":return false; }
            RectI r; var pos=new Pt();
            if(!GetClientRect(fg,out r) || !ClientToScreen(fg,ref pos)) return false;
            return Covers(pos.X,pos.Y,r.Right-r.Left,r.Bottom-r.Top,Forms.Screen.PrimaryScreen.Bounds);
        }

        [StructLayout(LayoutKind.Sequential)] struct MemoryStatus
        {
            public uint Size, Load;
            public ulong Total, Free, TotalPage, FreePage, TotalVirtual, FreeVirtual, FreeExtended;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus state);
        public static string Status()
        {
            var report=new StringBuilder("Laptop snapshot  ·  " + DateTime.Now.ToString("h:mm tt"));
            try
            {
                var power=Forms.SystemInformation.PowerStatus;
                if (power.BatteryLifePercent<=1 && power.BatteryLifePercent>=0)
                    report.AppendFormat("\nBattery     {0:0}%  ·  {1}",power.BatteryLifePercent*100,power.PowerLineStatus==Forms.PowerLineStatus.Online?"Plugged in":"On battery");
                var ram=new MemoryStatus(); ram.Size=(uint)Marshal.SizeOf(ram);
                if(GlobalMemoryStatusEx(ref ram)) report.AppendFormat("\nMemory   {0:0.0} of {1:0.0} GB in use",(ram.Total-ram.Free)/1073741824.0,ram.Total/1073741824.0);
                var disk=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                report.AppendFormat("\nDrive {0}     {1:0.0} GB free",disk.Name.TrimEnd('\\'),disk.AvailableFreeSpace/1073741824.0);
            }
            catch(Exception) {report.Append("\nSome readings are unavailable.");}
            return report.ToString();
        }

        public static string AgentBinary(bool codex)
        {
            if(codex)
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"npm\node_modules\@openai\codex\node_modules\@openai\codex-win32-x64\vendor\x86_64-pc-windows-msvc\codex\codex.exe");
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@".local\bin\claude.exe");
        }
    }

    internal sealed partial class Dock : Window
    {
        readonly LocalAI brain;
        readonly Storage store;
        readonly Preferences prefs;
        internal const int Chat=0, Agents=1, Arcade=2, Config=3, Edit=4, GridGame=5, Rally=6;
        internal int page;
        readonly string home;
        readonly DispatcherTimer watch = new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(650)};
        readonly DispatcherTimer toastTimer = new DispatcherTimer {Interval=TimeSpan.FromSeconds(3.8)};
        Forms.NotifyIcon tray;
        System.Drawing.Icon trayIcon;
        EventWaitHandle wake;
        IntPtr hwnd, previous;
        bool expanded, hideAll, gameHidden, dialog, quitting, registered, storageWarning;
        string shortcut="Ctrl + Alt + Space";
        Agent Current {get{return prefs.Team[prefs.Selected];}}
        Border docklet, leftEye, rightEye, signal, shell, toast;
        Grid panelContent;
        TextBlock toastText, voiceStatusText;
        Border voiceStatusBox;
        FrameworkElement headerFace;
        Grid main;
        Grid nav;
        ContentControl body;
        PulseGrid gridGame;
        OrbitRally rallyGame;
        Agent editing;
        double panelH,panelW;

        public Dock(string dataFolder=null,string engineFolder=null)
        {
            home=dataFolder??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NoxDock");
            store=new Storage(home);
            brain=new LocalAI(engineFolder??Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Engine"));
            try {prefs=store.Read();}
            catch(Exception)
            {
                prefs=new Preferences(); storageWarning=true;
            }
            Title="Nox Dock"; WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize; AllowsTransparency=true;
            ShowInTaskbar=false; Topmost=true; ShowActivated=false; Background=Brushes.Transparent;
            FontFamily=new FontFamily("Segoe UI"); Foreground=Ink; UseLayoutRounding=true;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
            BuildShell();
            toastTimer.Tick+=delegate{toast.Visibility=Visibility.Collapsed;toastTimer.Stop();};
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Key==Key.Escape && expanded) { BackFromTool(); e.Handled=true; }
                if(e.Key==Key.K && Keyboard.Modifiers==ModifierKeys.Control && expanded && CanInterrupt())
                {OpenQuick();e.Handled=true;}
            };
            Deactivated+=delegate {
                Dispatcher.BeginInvoke(new Action(delegate {
                    if(!IsActive && expanded && !dialog && !quitting) Tuck();
                }),DispatcherPriority.Background);
            };
            Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs args) {
                if(!quitting) {args.Cancel=true; Tuck();}
            };
        }
        void BuildShell()
        {
            var root=new Grid { ClipToBounds=true };
            BuildMotion(root);
            BuildPersonality();
            main=Layout(true,58,42,-1);
            headerFace=NoxArt.Face(32);
            var title=Row(headerFace,Gap(Label("Nox",20,Ink,true),8,0,0),Gap(Dot(brain.Ready?Mint:Pink,6),13,3,0),Gap(Label(brain.Ready?"On device":"Engine missing",12,brain.Ready?Mint:Pink,true),6,1,0));
            var actions=Row(Square("search","Quick actions",OpenQuick,Mint),
                Gap(Square("gear","Settings",delegate { Go(page==Config?Chat:Config); }),3),
                Gap(Square("up","Tuck under the camera  ·  Esc",Tuck),5));
            Add(main,Pair(title,actions));
            Add(main,new Border {Background=AccentLine,Height=1,Opacity=.65,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false});
            nav=Add(main,Layout(false,-1,-1,-1),1);
            nav.Background=Clear;
            body=Add(main,new ContentControl{ HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch },2);
            body.Margin=new Thickness(0,15,0,0);
            shell=Box(main,Clear);
            shell.Padding=new Thickness(23,0,23,21);
            shell.RenderTransformOrigin=new Point(.5,0);
            shell.RenderTransform=panelTransform;
            Add(panelContent,shell);
            toastText=Wrap("",13,Ink);
            toast=Add(panelContent,Box(toastText,ColorOf("#303B50"),12,12,ColorOf("#526783")));
            toast.VerticalAlignment=VerticalAlignment.Bottom;
            toast.Margin=new Thickness(26,0,26,20);
            toast.Visibility=Visibility.Collapsed;
            toast.MouseLeftButtonUp+=delegate {toast.Visibility=Visibility.Collapsed;};
            voiceStatusText=Label("",12.5,Mint,true);
            voiceStatusBox=Add(panelContent,Box(Row(Dot(Pink,7),Gap(voiceStatusText,7)),ColorOf("#132737"),11,9,ComposerEdge));
            voiceStatusBox.HorizontalAlignment=HorizontalAlignment.Center;
            voiceStatusBox.VerticalAlignment=VerticalAlignment.Bottom;
            voiceStatusBox.Margin=new Thickness(0,0,0,122);
            voiceStatusBox.IsHitTestVisible=false;
            voiceStatusBox.Visibility=Visibility.Collapsed;
            Add(root,docklet);
            Content=root;
            ResizeDock(false);
        }
        void Save()
        {
            if(storageWarning) {Notify("Saved settings could not be read. Changes are temporary for this session.");return;}
            try {store.Save(prefs);} catch(Exception) {Notify("Could not save preferences. Check Windows folder permissions.");}
        }
        void Notify(string text)
        {
            toastText.Text=text;
            toast.Visibility=Visibility.Visible;
            toastTimer.Stop();toastTimer.Start();
        }
        void VoiceStatus(string text)
        {
            if(voiceStatusBox==null)return;
            voiceStatusText.Text=text??"";
            voiceStatusBox.Visibility=text==null?Visibility.Collapsed:Visibility.Visible;
        }
        internal void Start(EventWaitHandle request)
        {
            wake=request;
            hwnd=new WindowInteropHelper(this).EnsureHandle();
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
            registered=Desktop.RegisterHotKey(hwnd,102,0x4003,0x20);
            if(!registered)
            {
                registered=Desktop.RegisterHotKey(hwnd,102,0x4003,0x4E);
                shortcut=registered?"Ctrl + Alt + N":"Shortcut unavailable";
            }
            docklet.ToolTip="Open Nox  ·  "+shortcut;
            trayIcon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            tray=new Forms.NotifyIcon { Icon=trayIcon,Text="Nox Dock  ·  "+shortcut,Visible=true };
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("Open Nox",null,delegate{Open();});
            menu.Items.Add("Quick actions",null,delegate{OpenQuick();});
            menu.Items.Add("Tuck under camera",null,delegate {hideAll=false; Tuck();});
            menu.Items.Add("Hide until reopened",null,delegate {hideAll=true; Tuck();});
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Settings",null,delegate{Open();Go(Config);});
            menu.Items.Add("Quit Nox",null,delegate{Quit();});
            tray.ContextMenuStrip=menu;
            tray.BalloonTipClicked+=delegate{if(CanInterrupt()){Open();Go(alertPage);}};
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e){ if(e.Button==Forms.MouseButtons.Left) Toggle(); };
            watch.Tick+=delegate{CheckScreen();};
            watch.Start();
            RegisterTools();
            Tuck();
            Application.Current.SessionEnding+=delegate{Quit();};
        }
        IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
            if(msg==0x21 && !expanded) {handled=true;return new IntPtr(3);} // Click without taking focus.
            if(msg==0x312)
            {
                if(w.ToInt32()==102){Toggle();handled=true;}
                else handled=ToolsHotkey(w.ToInt32());
            }
            if(msg==0x7e || msg==0x2e || msg==0x02e0 || msg==0x1a)
                Dispatcher.BeginInvoke(new Action(RefreshDockBounds));
            return IntPtr.Zero;
        }
        void CheckScreen()
        {
            if(quitting || dialog) return;
            if(wake!=null && wake.WaitOne(0)){Open();return;}
            bool fullscreen=prefs.HideForGames && Desktop.FullScreen(hwnd);
            if(fullscreen && !gameHidden)
            {
                Tuck();
            }
            if(!fullscreen && gameHidden)
            {
                gameHidden=false;
                if(!hideAll && !expanded) { ShowActivated=false; Show(); }
            }
        }
        void Toggle() {if(expanded) Tuck();else Open();}
        void Open()
        {
            if(quitting || dialog)return;
            IntPtr foreground=Desktop.GetForegroundWindow();
            if(foreground!=hwnd)previous=foreground;
            Desktop.CanActivate(hwnd,true);
            expanded=true;hideAll=false;gameHidden=false;
            PreparePanel();
            if(body.Content==null)Go(Chat);
            ShowActivated=true;Show();Activate();
            GameVisibility();
            AnimateDock(true);
            if(storageWarning) Notify("Saved settings could not be read. Changes are temporary.");
            if(page==Chat) {Current.Unread=false;RefreshSignal(); FocusInput();}
        }
        void Tuck()
        {
            CancelVoice();
            bool wasActive=Desktop.GetForegroundWindow()==hwnd;
            expanded=false;toast.Visibility=Visibility.Collapsed;
            GameVisibility();ShowActivated=false;
            Desktop.CanActivate(hwnd,false);
            if(wasActive && previous!=IntPtr.Zero)Desktop.SetForegroundWindow(previous);
            previous=IntPtr.Zero;
            gameHidden=prefs.HideForGames && Desktop.FullScreen(hwnd);
            if(gameHidden||hideAll)
            {
                Hide();
                ResizeDock(false);
            }
            else
            {
                if(!IsVisible || Desktop.GetForegroundWindow()==hwnd)
                {
                    // Hiding forces focus away if Windows declined to restore the previous window.
                    Hide();
                    ResizeDock(false);
                    Show();
                }
                else AnimateDock(false);
            }
        }
        void Quit()
        {
            if(quitting)return;
            quitting=true;
            StopDockMotion();
            StopPersonality();
            watch.Stop();toastTimer.Stop();
            CloseTools();
            StopAll();Save();
            if(registered)Desktop.UnregisterHotKey(hwnd,102);
            if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();}
            if(trayIcon!=null)trayIcon.Dispose();
            Application.Current.Shutdown();
        }
        void GameVisibility()
        {
            if(gridGame!=null)gridGame.SetActive(expanded && page==GridGame);
            if(rallyGame!=null)rallyGame.SetActive(expanded && page==Rally);
            SyncPersonality();
        }
        void RefreshSignal()
        {
            bool busy=prefs.Team.Exists(a=>a.State!="");
            bool unseen=prefs.Team.Exists(a=>a.Unread);
            signal.Visibility=busy||unseen?Visibility.Visible:Visibility.Hidden;
            signal.Background=busy?Lilac:Mint;
            leftEye.Background=rightEye.Background=busy?EyeViolet:EyeMint;
            irisHalo.GradientStops[0].Color=busy?Color.FromArgb(184,179,122,255):Color.FromArgb(184,73,255,226);
        }
        void UpdateNav()
        {
            nav.Children.Clear();
            var bg=Add(nav,Box(null,ColorOf("#B0091021"),13,0,ColorOf("#534B6082")));Grid.SetColumnSpan(bg,3);
            string[] items={"Chat","Agents","Arcade"};
            int active=page==GridGame || page==Rally || page==Library || page==LibraryEdit?Arcade:
                page==Edit || page==Workspaces || page==WorkspaceEdit || page==Handoff?Agents:page;
            for(int i=0;i<items.Length;i++)
            {
                int index=i; bool on=index==active;
                Brush tint=on?Mint:Faint;
                var icon=Symbol(items[i],tint);
                var content=Row(icon,Gap(Label(items[i],13.5,tint,true),7));
                if(i==1 && prefs.Team.Exists(a=>a.Unread || a.State!="")) content.Children.Add(Gap(Dot(Lilac,5),6));
                var tab=ButtonOf(content,delegate{Go(index);},on?ActiveTab:Clear,34,Double.NaN,null,on?ColorOf("#495A91A5"):null);
                tab.Margin=new Thickness(4,0,4,0);
                System.Windows.Automation.AutomationProperties.SetName(tab,items[i]);
                Add(nav,tab,0,i);
            }
        }
        internal void Go(int target)
        {
            if(page==Chat && target!=Chat)CancelVoice();
            if(target<=Rally && target!=Config && target!=Edit)lastMainPage=target;
            toast.Visibility=Visibility.Collapsed;
            page=target;
            heroScene=null;
            body.Content=null;
            if(page==Chat && expanded)Current.Unread=false;
            UpdateNav();
            switch(page)
            {
                case Chat: body.Content=ChatPage();break;
                case Agents: body.Content=AgentsPage();break;
                case Edit: body.Content=Editor();break;
                case Config: body.Content=SettingsPage();break;
                case Arcade: body.Content=ArcadePage();break;
                case GridGame: case Rally: body.Content=GamePage();break;
                case Quick: body.Content=QuickPage();break;
                case Workspaces: body.Content=WorkspacesPage();break;
                case WorkspaceEdit: body.Content=WorkspaceEditor();break;
                case Notes: body.Content=NotesPage();break;
                case NoteEdit: body.Content=NoteEditor();break;
                case ReminderEdit: body.Content=ReminderEditor();break;
                case Library: body.Content=LibraryPage();break;
                case LibraryEdit: body.Content=LibraryEditor();break;
                case Handoff: body.Content=HandoffPage();break;
                case OpenTarget: body.Content=OpenTargetPage();break;
            }
            GameVisibility();RefreshSignal();
            if(page==Chat && expanded)FocusInput();
        }
    }
}
