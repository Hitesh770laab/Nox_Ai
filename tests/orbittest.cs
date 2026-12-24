using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using Nox;
internal static class OrbitTest
{
    static OrbitRally game;
    static BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Get(string field) { return game.GetType().GetField(field,flags).GetValue(game); }
    static void Set(string field, object val) { game.GetType().GetField(field,flags).SetValue(game,val); }
    static void Do(string method, params object[] args) { game.GetType().GetMethod(method,flags).Invoke(game,args); }
    static void Ensure(bool check, string test) { if (!check) throw new Exception(test); }
    static void Save(string suffix,int width=414,int height=438)
    {
        var s = new Size(width,height);
        game.Measure(s); game.Arrange(new Rect(s)); game.UpdateLayout();
        var bmp = new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bmp.Render(game);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var fs=File.Create(@"build\tests\orbittest_"+suffix+".png")) enc.Save(fs);
        Console.WriteLine(suffix);
    }
    [STAThread] public static void Main()
    {
        try {
            game = new OrbitRally();
            Set("random",new Random(184));
            game.Background=new SolidColorBrush(Color.FromRgb(17,20,28));
            Save("ready");
            game.SetActive(true);
            Do("Play");
            for (int i=0;i<190;i++) Do("Advance",1.0/180);
            Do("UpdateControls");
            Save("running");
            game.SetActive(false);
            Ensure(!((Stopwatch)Get("clock")).IsRunning && Get("phase").ToString()=="Paused","Pause on hide");
            Save("paused",350,328);
            game.SetActive(true);
            Ensure(!((Stopwatch)Get("clock")).IsRunning,"Manual resume");
            Do("Play");
            Ensure(((Stopwatch)Get("clock")).IsRunning && Get("phase").ToString()=="Playing","Manual resume");
            Set("vy",360.0); Set("y",293.5); Set("x",207.0); Set("player",207.0); Set("vx",0.0); 
            Do("Advance",1.0/180);
            Ensure((double)Get("vy")<0 && (double)Get("speed")>246,"Player bounce");
            Set("vy",-360.0); Set("y",38.1); Set("x",207.0); Set("bot",207.0);
            Do("Advance",1.0/180);
            Ensure((double)Get("vy")>0,"Bot bounce");
            Set("vx",-360.0); Set("x",15.1);
            Do("Advance",1.0/180);
            Ensure((double)Get("vx")>0,"Left wall");
            Set("vx",360.0); Set("x",398.9);
            Do("Advance",1.0/180);
            Ensure((double)Get("vx")<0,"Right wall");
            Set("vy",-360.0); Set("y",-6.9);
            Do("Advance",1.0/180);
            Ensure((int)Get("playerScore")==1,"Scoring");
            Save("point");
            for(int i=1;i<5;i++)Do("Score",true);
            Ensure(Get("phase").ToString()=="End" && !((Stopwatch)Get("clock")).IsRunning,"End match");
            Save("end");
            Do("Play");
            Ensure((int)Get("playerScore")==0 && (int)Get("botScore")==0,"Replay");
            foreach(bool level in new bool[]{false,true})
            {
                Do("Difficulty",level);
                int user=0,ai=0;
                for(int i=0;i<6;i++)
                {
                    Do("Reset");
                    Do("Play");
                    int frames=0;
                    while(Get("phase").ToString()=="Playing" && frames < 180*600) 
                    {
                        if (frames%30==0) {Set("mouse",true);Set("mouseX",(double)Get("x")+22);} 
                        Do("Advance",1.0/180);
                        frames++;
                    }
                    Ensure(Get("phase").ToString()=="End","Match ended in time");
                    Console.WriteLine("Game " + i + " after " + frames/180 + "s " + Get("playerScore") + "-" + Get("botScore"));
                    user+=(int)Get("playerScore"); ai+=(int)Get("botScore");
                }
                Console.WriteLine((level ? "Expert" : "Casual") + " rallies: " + user + "-" + ai);
            }
            Console.WriteLine("OK");
        } catch(Exception e){ Console.WriteLine(e.ToString()); Environment.ExitCode=1; }
    }
}
