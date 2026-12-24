using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Diagnostics;
using System.Windows.Threading;
using AI=Nox.PulseGrid.Strategy;
using Nox;
class GridTest
{
 static void Check(bool pass,string note) { if (!pass) throw new Exception(note); }
 static T Get<T>(PulseGrid game,string name)
 {
   return (T)typeof(PulseGrid).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(game);
 }
 static void Draw(PulseGrid game, int width, int height, string name)
 {
   game.Background = new SolidColorBrush(Color.FromRgb(17,20,28));
   Size size = new Size(width,height);
   game.Measure(size); game.Arrange(new Rect(size));game.UpdateLayout();
   RenderTargetBitmap bitmap = new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);
   bitmap.Render(game);
   PngBitmapEncoder png = new PngBitmapEncoder();
   png.Frames.Add(BitmapFrame.Create(bitmap));
   using(var stream = File.Create("build/tests/gridtest-"+name+".png"))png.Save(stream);
 }
 static int Bits(params int[] values) {int n=0;foreach(int v in values)n|=1<<v;return n;}
 static void Click(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 static void Tick(PulseGrid game){typeof(PulseGrid).GetMethod("Reply",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(game,new object[]{null, EventArgs.Empty});}
 [STAThread]
 static void Main()
 {
   Random r = new Random(25);
   Check(AI.Win(Bits(0,1,2,3))!=0,"row");
   Check(AI.Win(Bits(5,10,15,20))!=0,"column");
   Check(AI.Win(Bits(6,12,18,24))!=0,"diagonal");
   Check(AI.Win(Bits(9,13,17,21))!=0,"anti diagonal");
   Check(AI.Win(Bits(3,4,5,6))==0,"wrap-around");
   Check(AI.Choose(Bits(12,13,14),Bits(0,1,2),false,r)==11,"prioritize win");
   Check(AI.Choose(Bits(7,13),Bits(0,1,2),true,r)==3,"block");
   Stopwatch sw = Stopwatch.StartNew();
   long peak=0,total=0;
   int hardWins=0, easyWins=0, turns=0;
   for(int j=0;j<16;j++)
   {
     int h=0,c=0;
     for(int ply=0;ply<25;ply++)
     {
       bool expert = (ply+j)%2==1;
       sw.Restart();
       int i = AI.Choose(h,c,expert,r);
       sw.Stop();
       if(expert) {peak=Math.Max(peak,sw.ElapsedMilliseconds);total+=sw.ElapsedMilliseconds;turns++;}
       Check(i>=0&&i<25&&((h|c)&(1<<i))==0,"legal");
       h|=1<<i;
       if(AI.Win(h)!=0){if(expert)hardWins++;else easyWins++;break;}
       int temp=h;h=c;c=temp;
     }
   }
   Console.WriteLine("Expert vs casual {0} to {1} in 16. Expert ms per turn mean {2:0.0}, peak {3}",hardWins,easyWins,total/(double)turns,peak);
   PulseGrid game = new PulseGrid();
   Button[] tiles = Get<Button[]>(game,"tiles");
   Draw(game,414,438,"start");
   Click(tiles[12]);
   Check(Get<bool>(game,"waiting"),"scheduled");
   game.SetActive(false);Tick(game);
   Check(Get<int>(game,"computer")==0,"paused");
   game.SetActive(true);Tick(game);
   Check(Get<int>(game,"computer")!=0,"resumed");
   Click(Get<Button>(game,"expert"));
   Draw(game,350,328,"small");
   for(int i=0;i<25;i++)
   {
     if(!tiles[i].IsEnabled)continue;
     Click(tiles[i]);
     Tick(game);
     if(i==3)Draw(game,350,328,"small");
     if(Get<bool>(game,"finished"))break;
   }
   Draw(game,414,438,"end");
   Check(Get<bool>(game,"finished"),"round ended");
   Check(!Get<DispatcherTimer>(game,"reply").IsEnabled,"timer stopped");
   Click((Button)((Grid)game.Children[2]).Children[1]);
   Check(Get<int>(game,"computer")==0&&Get<int>(game,"human")==0,"board reset");
   Console.WriteLine("All checks passed.");
 }
}
