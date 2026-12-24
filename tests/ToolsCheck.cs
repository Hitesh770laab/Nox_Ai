using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Speech.Recognition;
using System.Diagnostics;
using Nox;
namespace Nox
{
    internal sealed partial class Dock
    {
        static void Assert(bool value,string name)
        {
            if(!value)throw new InvalidOperationException(name);
            Console.WriteLine("PASS "+name);
        }
        static IEnumerable<DependencyObject> Walk(DependencyObject item)
        {
            yield return item;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++)
                foreach(var node in Walk(VisualTreeHelper.GetChild(item,i)))yield return node;
        }
        T Find<T>(string name) where T:FrameworkElement
        {
            var view=(FrameworkElement)Content;
            view.Measure(new Size(Width,Height));view.Arrange(new Rect(0,0,Width,Height));view.UpdateLayout();
            var item=Walk(view).OfType<T>().FirstOrDefault(n=>AutomationProperties.GetName(n)==name);
            if(item==null)throw new InvalidOperationException("Missing control "+name);
            return item;
        }
        void Press(string name)
        {
            Find<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void SetField(string name,string value) {Find<TextBox>(name).Text=value;}
        void SnapshotTool(string name)
        {
            var el=(FrameworkElement)Content;
            el.Measure(new Size(Width,Height));el.Arrange(new Rect(0,0,Width,Height));el.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)(Width*1.25),(int)(Height*1.25),120,120,PixelFormats.Pbgra32);
            bmp.Render(el);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create("build/tests/view-tool-"+name+".png"))encoder.Save(f);
        }
        public void VerifyTools()
        {
            expanded=true;
            ResizeDock(true);
            Go(Quick);SnapshotTool("actions");
            SetField("Search quick actions","orbit rally");
            Press("Orbit Rally");
            Assert(page==Rally,"search opens Orbit Rally from the normal entry point");
            quickQuery="";Go(Quick);
            Press("Workspaces");
            var workspace=new Workspace {Title="Test project",Folder=home,AgentId=prefs.Team[1].Id,Instructions="Use plain English."};
            Directory.CreateDirectory(home);
            ToolsData.Workspaces.Add(workspace);
            Go(Workspaces);SnapshotTool("workspaces");
            ActivateWorkspace(workspace);
            Assert(Current==prefs.Team[1] && ToolsData.Active.Id==workspace.Id,"workspace activates its chosen agent");
            Current.Log.Add(new Turn {Question="Global question",Answer="Global answer"});
            Current.Log.Add(new Turn {Question="Project question",Answer="Project answer",WorkspaceId=workspace.Id});
            string projectPrompt=LocalAI.Format(Current,"Next",workspace.Instructions,workspace.Id);
            Assert(projectPrompt.Contains("Project answer") && !projectPrompt.Contains("Global answer") && projectPrompt.Contains("Use plain English."),"workspace model context stays separate");
            Go(Chat);input.Text="Workspace draft";
            ToolsData.ActiveWorkspace=null;Go(Chat);
            Assert(input.Text=="","project draft stays out of general chat");
            ActivateWorkspace(workspace);
            Assert(input.Text=="Workspace draft","project draft restored when returning");
            AppendToDraft(Current,"sample selection",true);
            Assert(input.Text.Contains("sample selection") && running==null,"selected text arrives in a draft without sending");
            BeginHandoff(null);SnapshotTool("handoff");
            Assert(HandoffText(" test ","rule").Contains("rule\n\nTask\ntest"),"handoff preview includes exact workspace context");
            Assert(QuoteNativeArgument("a\"b\\")=="\"a\\\"b\\\\\"","quoted CLI handoff preserves quotes and trailing slash");
            Go(Notes);Press("New note");SetField("Title","Packing");SetField("Note","USB cable\nLaptop charger");
            var root=(FrameworkElement)Content;
            var toggle=Walk(root).OfType<CheckBox>().First(b=>b.Content.ToString().StartsWith("Checklist"));
            toggle.IsChecked=true;
            Press("Save note");
            Assert(ToolsData.Notes.Single().Checklist,"checklist saved through the editor");
            Go(Notes);SnapshotTool("notes");
            Assert(AddReminder("Future test",DateTime.UtcNow.AddMinutes(2)),"future reminder scheduled");
            var reminder=ToolsData.Reminders.Single();
            reminder.DueUtcTicks=DateTime.UtcNow.AddSeconds(-1).Ticks;
            TickTools();
            Assert(reminder.Delivered,"due reminder delivered by scheduler");
            Go(Library);
            ToolsData.Games.Add(new GameEntry{Title="Example game",Launch="example.exe"});
            var game=ToolsData.Games.Single();
            trackedGame=game;gameStarted=DateTime.UtcNow.AddSeconds(-123);
            EndGameSession(DateTime.UtcNow,true);
            Assert(game.Sessions==1 && game.PlaySeconds==123,"PC game summary records session length");
            Go(Library);SnapshotTool("games");
            Go(GridGame);RecordArcadeResult(true,true);RecordArcadeResult(true,true);RecordArcadeResult(true,false);
            Assert(ToolsData.GridBest==2 && gridStreak==0,"arcade best streak updates and survives a loss");
            ToolsData.Quiet=true;SyncPersonality();
            Assert(!pointerTimer.IsEnabled && !expressionRendering,"quiet mode stops mascot effects");
            prefs.Remember=true;
            Save();
            var loaded=store.Read();
            Assert(loaded.Organizer.Notes.Count==1 && loaded.Organizer.ActiveWorkspace==workspace.Id &&
                loaded.Organizer.Reminders.Single().Delivered && loaded.Organizer.Games.Single().Sessions==1 &&
                loaded.Organizer.GridBest==2 && loaded.Team[1].Id==workspace.AgentId,"organizer data and agent references round-trip");
            Go(Config);SnapshotTool("settings");
            var recognizer=SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault();
            if(recognizer==null)
            {
                Console.WriteLine("SKIP Optional Windows desktop speech recognizer isn't installed.");
                return;
            }
            using(var desktopSpeech=new SpeechRecognitionEngine(recognizer))
            {
                desktopSpeech.LoadGrammar(new DictationGrammar());
                Assert(desktopSpeech.RecognizerInfo!=null,"Windows speech engine accepts the dictation grammar ("+recognizer.Culture.Name+")");
            }
        }
    }
}
class Check
{
    [STAThread]static int Main()
    {
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        try
        {
            var dock=new Nox.Dock(Path.GetFullPath("build/tests/tools-test-"+Guid.NewGuid().ToString("N")),Path.GetFullPath("build/Nox/Engine"));
            dock.VerifyTools();
            return 0;
        }
        catch(Exception error){Console.WriteLine(error);return 1;}
        finally {app.Shutdown();}
    }
}
