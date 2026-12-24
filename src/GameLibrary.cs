using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Nox
{
    internal sealed partial class Dock
    {
        GameEntry gameEdit;
        GameEntry trackedGame;
        DateTime waitForGame,gameStarted,lastGamePoll,lastSeenRunning;
        int gridStreak,rallyStreak;

        FrameworkElement LibraryPage()
        {
            var add=ActionBtn("Add game",delegate{
                if(ToolsData.Games.Count>=35){Notify("You can add up to 35 games.");return;}
                gameEdit=null;Go(LibraryEdit);
            },MintWell,Mint,"plus");
            var list=Stack(ToolHeading("PC game library",delegate{Go(Quick);},add),
                Gap(Wrap("Add a game executable or launcher shortcut. Nox tracks sessions started here."),0,8,0,15));
            foreach(var entry in ToolsData.Games.OrderByDescending(g=>g.LastEndedUtcTicks))
            {
                var game=entry;
                var desc=game==trackedGame?(gameStarted==default(DateTime)?"Waiting for the game to start…":"Session in progress"):
                    game.Sessions==0?(GameExecutable(game)==null?"Launcher only · add an .exe to track":"Ready to play"):
                    PlayTime(game.PlaySeconds)+" total  ·  "+game.Sessions+(game.Sessions==1?" session":" sessions");
                var details=Stack(Label(game.Title,16,Ink,true),Gap(Label(desc,12,Muted),0,3));
                if(game.Sessions>0)
                    details.Children.Add(Gap(Label("Last session  ·  "+PlayTime(game.LastSeconds),12,Faint),0,4));
                list.Children.Add(ToolCard(Pair(details,Row(
                    ActionBtn("Play",delegate{LaunchGame(game);},MintWell,Mint,"launch"),
                    Gap(Square("edit","Edit "+game.Title,delegate{
                        if(trackedGame==game){Notify("Finish the tracked session before editing this entry.");return;}
                        gameEdit=game;Go(LibraryEdit);
                    }),4)))));
            }
            if(ToolsData.Games.Count==0)
                list.Children.Add(ToolCard(Wrap("Choose Add game and browse to the game’s .exe, desktop shortcut or launcher shortcut.",14)));
            return Scroll(list);
        }

        FrameworkElement LibraryEditor()
        {
            var item=gameEdit;
            var name=Input(item==null?"":item.Title,48);
            var launch=item==null?null:item.Launch;
            var tracking=item==null?null:item.ProcessPath;
            var launchLabel=Label(launch??"None chosen",12,Muted);
            var trackingLabel=Label(tracking??"Required for tracking through a shortcut",12,Muted);
            var choose=ActionBtn("Choose launch file",delegate {
                string path=PickFile("Choose a game or launcher","Games and shortcuts|*.exe;*.lnk;*.url",
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
                if(path==null || !IsLaunchFile(path))return;
                launch=path;launchLabel.Text=launch;launchLabel.ToolTip=launch;
                if(name.Text.Trim().Length==0)name.Text=Path.GetFileNameWithoutExtension(path);
            },Shade,Ink,"folder");
            var process=ActionBtn("Choose game executable",delegate{
                string path=PickFile("Choose the game executable to track","Program files|*.exe",launch==null?null:Path.GetDirectoryName(launch));
                if(path!=null && ".exe".Equals(Path.GetExtension(path),StringComparison.OrdinalIgnoreCase))
                {tracking=path;trackingLabel.Text=tracking;trackingLabel.ToolTip=tracking;}
            },Shade,Ink,"folder");
            var save=ActionBtn("Save game",delegate {
                var title=name.Text.Trim();
                if(title.Length==0 || !File.Exists(launch)){Notify("Enter a name and choose the game or launcher.");return;}
                if(ToolsData.Games.Exists(g=>g!=item && g.Title.Equals(title,StringComparison.CurrentCultureIgnoreCase)))
                    {Notify("A game with that name is already saved.");return;}
                var game=item??new GameEntry();
                game.Title=title;game.Launch=launch;game.ProcessPath=tracking;
                if(item==null)ToolsData.Games.Add(game);
                Save();Go(Library);
            },Mint,Dark,"tick",40);
            var remove=item==null?null:ActionBtn("Delete",delegate{
                Confirm("Delete library entry?","Remove "+item.Title+" and its playtime from Nox?",delegate{
                    ToolsData.Games.Remove(item);Save();Go(Library);
                });
            },Clear,Pink,"bin",40);
            return Scroll(Stack(ToolHeading(item==null?"Add a PC game":"Edit PC game",delegate{Go(Library);}),Field("Game name",name,40),
                Gap(choose,0,13),Gap(launchLabel,3,6),Gap(process,0,13),Gap(trackingLabel,3,6),
                Gap(Wrap("If the shortcut opens Steam or another launcher first, choose the game’s own .exe for accurate playtime."),0,13),
                Gap(Pair(remove??(FrameworkElement)new Border(),save),0,15)));
        }

        void LaunchGame(GameEntry game)
        {
            if(trackedGame!=null){Notify("A PC game session is already being tracked. You can open other games from Windows.");return;}
            if(!File.Exists(game.Launch) || !IsLaunchFile(game.Launch)){Notify("That launch file has moved. Update it in the library.");return;}
            if(!String.IsNullOrEmpty(game.ProcessPath) && !File.Exists(game.ProcessPath))
            {Notify("The tracked executable has moved. Update it in the library.");return;}
            try
            {
                var launch=new ProcessStartInfo {FileName=game.Launch,UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(game.Launch)};
                using(var process=Process.Start(launch))
                {
                    string exe=GameExecutable(game);
                    if(!String.IsNullOrEmpty(exe))
                    {
                        trackingPath=exe;
                        trackedGame=game;
                        waitForGame=DateTime.UtcNow.AddMinutes(3);
                        gameStarted=default(DateTime);
                        lastGamePoll=default(DateTime);
                    }
                }
                Tuck();
            }
            catch(Exception){Notify("Windows couldn’t launch that game.");}
        }

        string trackingPath;
        static string GameExecutable(GameEntry game)
        {
            if(!String.IsNullOrEmpty(game.ProcessPath))return game.ProcessPath;
            return ".exe".Equals(Path.GetExtension(game.Launch),StringComparison.OrdinalIgnoreCase)?game.Launch:null;
        }
        static bool GameIsRunning(string path)
        {
            var processes=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
            try
            {
                foreach(var process in processes)
                {
                    try {
                        if(!process.HasExited && String.Equals(process.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase))return true;
                    }
                    catch(System.ComponentModel.Win32Exception){}
                    catch(InvalidOperationException){}
                }
                return false;
            }
            finally {foreach(var process in processes)process.Dispose();}
        }

        void TickGameSession(DateTime now)
        {
            if(trackedGame==null || (now-lastGamePoll).TotalSeconds<2)return;
            lastGamePoll=now;
            if(GameIsRunning(trackingPath))
            {
                if(gameStarted==default(DateTime))
                {
                    gameStarted=now;
                    if(expanded && page==Library)Go(Library);
                }
                lastSeenRunning=now;
                return;
            }
            if(gameStarted==default(DateTime))
            {
                if(now>=waitForGame)
                {
                    trackedGame=null;
                    if(expanded && page==Library)Go(Library);
                    Alert("Nox game library","Game tracking didn’t start. Check the game executable in your library.",Library);
                }
            }
            else if((now-lastSeenRunning).TotalSeconds>=4)EndGameSession(lastSeenRunning.AddSeconds(1),true);
        }

        void EndGameSession(DateTime end,bool notify)
        {
            var game=trackedGame;
            if(game==null)return;
            trackedGame=null;
            if(gameStarted==default(DateTime))return;
            long seconds=Math.Max(1,(long)(end-gameStarted).TotalSeconds);
            gameStarted=default(DateTime);
            game.LastEndedUtcTicks=end.Ticks;
            game.LastSeconds=seconds;
            game.PlaySeconds+=seconds;
            game.Sessions++;
            if(!quitting)
            {
                Save();
                if(expanded && page==Library)Go(Library);
                if(notify && ToolsData.GameSummary)Alert("Game session complete",game.Title+"  ·  "+PlayTime(seconds)+" played",Library);
            }
        }

        static string PlayTime(long seconds)
        {
            if(seconds<60)return seconds+" sec";
            long minutes=seconds/60;
            return minutes<60?minutes+" min":(minutes/60)+" hr "+(minutes%60)+" min";
        }

        void RecordArcadeResult(bool grid,bool playerWon)
        {
            int streak=grid?(gridStreak=playerWon?gridStreak+1:0):(rallyStreak=playerWon?rallyStreak+1:0);
            int best=grid?ToolsData.GridBest:ToolsData.RallyBest;
            if(streak<=best)return;
            if(grid)ToolsData.GridBest=streak;else ToolsData.RallyBest=streak;
            Save();
            React(true);
            Notify("New "+(grid?"Pulse Grid":"Orbit Rally")+" best · "+streak+" win"+(streak==1?"":"s")+" in a row");
        }
    }
}
