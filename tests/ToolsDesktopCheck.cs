using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace Nox
{
    internal sealed partial class Dock
    {
        public async void VerifyDesktopTools(string log)
        {
            var edit=new TextBox {Text="Sample source: only this phrase is selected.",FontSize=18};
            var host=new Window {Title="Nox test source",Content=edit,Width=400,Height=160};
            try
            {
                host.Show();host.Activate();edit.Focus();edit.Select(15,16);
                var handle=new WindowInteropHelper(host).Handle;
                var captured=await Task.Run(()=>ReadSelection(handle,false));
                if(captured!="only this phrase")throw new InvalidOperationException("Sample selection probe returned "+captured);
                File.AppendAllText(log,"PASS Windows UI Automation reads only the selected text in the test editor.\n");
                string exe=Process.GetCurrentProcess().MainModule.FileName;
                trackedGame=new GameEntry {Title="Test game",Launch=exe,ProcessPath=exe};
                trackingPath=exe;
                waitForGame=DateTime.UtcNow.AddSeconds(10);
                TickGameSession(DateTime.UtcNow);
                if(gameStarted==default(DateTime))throw new InvalidOperationException("Windows game process detection failed");
                File.AppendAllText(log,"PASS Nox matches a running executable by its complete path.\n");
                trackingPath=Path.Combine(home,Path.GetFileName(exe));
                TickGameSession(DateTime.UtcNow.AddSeconds(8));
                if(trackedGame!=null)throw new InvalidOperationException("Monitoring did not close the simulated missing-process session");
                File.AppendAllText(log,"PASS Missing process ends the tracked game session.\n");
            }
            catch(Exception error){File.AppendAllText(log,"FAIL "+error+Environment.NewLine);Environment.ExitCode=1;}
            finally {host.Close();Application.Current.Shutdown(Environment.ExitCode);}
        }
    }
}
class Check
{
    [STAThread]public static int Main(string[] args)
    {
        var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var dock=new Nox.Dock(Path.GetFullPath("build/tests/tools-native-"+Guid.NewGuid().ToString("N")),
            Path.GetFullPath("build/Nox/Engine"));
        app.MainWindow=dock;
        app.Startup+=delegate{dock.VerifyDesktopTools(Path.GetFullPath(args[0]));};
        return app.Run();
    }
}
