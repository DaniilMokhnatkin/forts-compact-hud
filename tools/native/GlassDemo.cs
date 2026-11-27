// Visual and numeric check harness for LiquidGlass / Squircle. Not shipped.
//   tools\compile_shaders.ps1
//   csc /target:exe /out:build\glass\GlassDemo.exe /r:System.Xaml.dll /r:System.Drawing.dll /r:<WPF refs>
//       tools\native\GlassDemo.cs setup\native\LiquidGlass.cs setup\native\Squircle.cs
//   build\glass\GlassDemo.exe <repository root> <output directory> [shots|check|idle|all]
// shots: PNGs of the real screen pixels (lens, scrolled, fallback, 150 %, sheet over glass, RenderTargetBitmap).
// check: the glass with every effect switched off must repaint exactly the pixels of its Source (the screen under
//        it is covered with magenta meanwhile, so a glass that paints nothing or paints it shifted fails).
// idle:  CPU time and layout passes while nothing moves.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Bitmap=System.Drawing.Bitmap;
using Graphics=System.Drawing.Graphics;
using Path=System.IO.Path;

// The application declares this once (Motion.cs); the demo does not compile that file.
[assembly:System.Windows.Markup.XmlnsDefinition("urn:forts-setup","FortsSetup")]

namespace FortsSetup {
    static class GlassDemo {
        [StructLayout(LayoutKind.Sequential)] struct Box {public int L,T,R,B;}
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Box box);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        static string root,output;
        static int failures;

        [STAThread] static int Main(string[] args) {
            if(args.Length<2){Console.WriteLine("usage: GlassDemo <repository root> <output directory> [shots|check|idle|all]");return 2;}
            root=Path.GetFullPath(args[0]);output=Path.GetFullPath(args[1]);Directory.CreateDirectory(output);
            string mode=args.Length>2?args[2]:"all";
            LiquidGlass.ShaderPath=Path.Combine(root,"setup","app","shaders","liquidglass.ps");
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            Exception failed=null;
            app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                try {
                    Console.WriteLine("render tier "+(RenderCapability.Tier>>16)+", ps_3_0 "+RenderCapability.IsPixelShaderVersionSupported(3,0)+", shader file "+File.Exists(LiquidGlass.ShaderPath));
                    if(mode=="shots"||mode=="all")Shots();
                    if(mode=="check"||mode=="all")Check();
                    if(mode=="idle"||mode=="all")Idle();
                } catch(Exception e) {failed=e;}
                app.Shutdown();
            }));
            app.Run();
            if(failed!=null){Console.WriteLine(failed);return 1;}
            Console.WriteLine(failures==0?"OK":"FAILED checks: "+failures);
            return failures==0?0:1;
        }

        // ---------- helpers ----------
        static void Pump(int ms) {
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(ms)};
            timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};timer.Start();
            Dispatcher.PushFrame(frame);
        }
        static Window Open(FrameworkElement content,string title) {
            var window=new Window{Title=title,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,
                WindowStartupLocation=WindowStartupLocation.Manual,Left=40,Top=44,Topmost=true,Content=content,UseLayoutRounding=true,
                FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI"),Foreground=Brush("#1D1D1F")};
            TextOptions.SetTextFormattingMode(window,TextFormattingMode.Display);
            window.Show();window.Activate();Pump(900);
            return window;
        }
        // Real pixels of the window as they are on the screen, shader output included.
        static Bitmap Grab(Window window) {
            window.Topmost=true;Pump(250);DwmFlush();DwmFlush();
            Box box;GetWindowRect(new WindowInteropHelper(window).Handle,out box);
            var bitmap=new Bitmap(box.R-box.L,box.B-box.T,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(bitmap))g.CopyFromScreen(box.L,box.T,0,0,bitmap.Size);
            return bitmap;
        }
        static void Save(Window window,string name) {
            string file=Path.Combine(output,name);
            using(var bitmap=Grab(window))bitmap.Save(file,System.Drawing.Imaging.ImageFormat.Png);
            Console.WriteLine("saved "+file);
        }
        static SolidColorBrush Brush(string hex){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;}
        static LinearGradientBrush Gradient(string top,string bottom){var b=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top),(Color)ColorConverter.ConvertFromString(bottom),90);b.Freeze();return b;}
        static ImageSource Asset(string name) {
            var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.UriSource=new Uri(Path.Combine(root,"setup","app","assets",name));image.EndInit();image.Freeze();return image;
        }
        static TextBlock Text(string text,double size,string colour,FontWeight weight) {
            return new TextBlock{Text=text,FontSize=size,Foreground=Brush(colour),FontWeight=weight,TextWrapping=TextWrapping.Wrap};
        }

        // ---------- the demo scene ----------
        const string Scene=@"
<Grid xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
      xmlns:f='urn:forts-setup' x:Name='Root' Width='1040' Height='680' Background='#F5F5F7' ClipToBounds='True'>
  <Grid x:Name='App'>
    <Grid x:Name='Behind' Background='#F5F5F7'>
      <ScrollViewer x:Name='Scroll' VerticalScrollBarVisibility='Hidden'><StackPanel x:Name='Feed'/></ScrollViewer>
    </Grid>
    <f:LiquidGlass x:Name='Sidebar' Source='{Binding ElementName=Behind}' Width='232' HorizontalAlignment='Left' Margin='10' Radius='22' Tint='#8CF7F7FA' BlurRadius='24'>
      <StackPanel x:Name='Nav' Margin='12,16,12,12'/>
    </f:LiquidGlass>
    <f:LiquidGlass x:Name='Dock' Source='{Binding ElementName=Behind}' Width='520' Height='72' Radius='100'
                   VerticalAlignment='Bottom' HorizontalAlignment='Center' Margin='242,0,0,18'>
      <StackPanel x:Name='Icons' Orientation='Horizontal' HorizontalAlignment='Center' VerticalAlignment='Center'/>
    </f:LiquidGlass>
    <f:LiquidGlass x:Name='Pill' Source='{Binding ElementName=Behind}' Width='210' Height='44' Radius='100'
                   VerticalAlignment='Top' HorizontalAlignment='Right' Margin='0,20,24,0'>
      <TextBlock Text='Liquid Glass  1.19' FontWeight='SemiBold' HorizontalAlignment='Center' VerticalAlignment='Center'/>
    </f:LiquidGlass>
    <f:LiquidGlass x:Name='Card' Source='{Binding ElementName=Behind}' Width='250' Height='170' Radius='30' Tint='#80F7F7FA' Dispersion='0.05'
                   VerticalAlignment='Top' HorizontalAlignment='Right' Margin='0,250,40,0'>
      <StackPanel Margin='22,18'>
        <TextBlock Text='Стекло' FontSize='20' FontWeight='Bold'/>
        <TextBlock Text='Фон размыт, а у кромки преломляется внутрь. Содержимое рисуется поверх резким.' TextWrapping='Wrap' Margin='0,6,0,0'/>
        <f:Squircle Radius='11' Background='#0A7AFF' Padding='16,7' Margin='0,14,0,0' HorizontalAlignment='Left'>
          <TextBlock Text='Установить' Foreground='White' FontWeight='SemiBold'/>
        </f:Squircle>
      </StackPanel>
    </f:LiquidGlass>
  </Grid>
  <Grid x:Name='SheetLayer'/>
</Grid>";

        static FrameworkElement BuildScene() {
            var scene=(FrameworkElement)XamlReader.Parse(Scene);
            var feed=(StackPanel)scene.FindName("Feed");
            for(int part=0;part<3;part++) {
                feed.Children.Add(new TextBlock{Text="Прицелы и интерфейс для Forts",FontSize=40,FontWeight=FontWeights.Bold,Margin=new Thickness(262,26,0,8),Foreground=Brush("#1D1D1F")});
                var photos=new WrapPanel{Margin=new Thickness(0,0,0,6)};
                foreach(string name in new[]{"bg_sky.png","bg_fire.png","theme_zors.jpg","bg_rocks.png","scene.png","hud_after.png"})
                    photos.Children.Add(new Squircle{Radius=18,ClipChild=true,Width=334,Height=154,Margin=new Thickness(6),Child=new Image{Source=Asset(name),Stretch=Stretch.UniformToFill}});
                feed.Children.Add(photos);
                var stripes=new StackPanel{Orientation=Orientation.Horizontal,Height=70};
                string[] colours={"#FF3B30","#FF9500","#FFCC00","#34C759","#00C7BE","#007AFF","#5856D6","#AF52DE","#FF2D55","#1D1D1F","#FFFFFF"};
                for(int i=0;i<104;i++)stripes.Children.Add(new Rectangle{Width=10,Fill=Brush(colours[i%colours.Length])});
                feed.Children.Add(stripes);
                var text=new StackPanel{Margin=new Thickness(24,12,24,8)};
                for(int i=0;i<5;i++)text.Children.Add(Text("Проверка читаемости: текст под стеклом должен угадываться, но не спорить с подписями поверх. 0123456789 ABCDEFGHIJKLMNOPQRSTUVWXYZ — строка "+(i+1)+".",
                    i==0?18:13,i%2==0?"#1D1D1F":"#0A5AD6",i==0?FontWeights.SemiBold:FontWeights.Normal));
                feed.Children.Add(text);
                var dots=new WrapPanel{Margin=new Thickness(10,4,10,4)};
                for(int i=0;i<36;i++)dots.Children.Add(new Ellipse{Width=44,Height=44,Margin=new Thickness(6),Fill=Brush(colours[(i*3+part)%colours.Length])});
                feed.Children.Add(dots);
                var dark=new Border{Background=Gradient("#101018","#2A1B4A"),Height=120,Margin=new Thickness(0,6,0,6)};
                dark.Child=new TextBlock{Text="Тёмный участок фона — кромка и тень не должны давать ореол",Foreground=Brushes.White,FontSize=22,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                feed.Children.Add(dark);
                var shapes=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(262,8,0,8)};
                foreach(double radius in new[]{0.0,12,24,36,60})shapes.Children.Add(new Squircle{Width=110,Height=72,Radius=radius,Margin=new Thickness(0,0,14,0),Background=Gradient("#64D2FF","#0A7AFF"),BorderBrush=Brush("#1D1D1F"),BorderThickness=2});
                feed.Children.Add(shapes);
            }
            var nav=(StackPanel)scene.FindName("Nav");
            nav.Children.Add(Text("Forts Setup",17,"#1D1D1F",FontWeights.Bold));
            nav.Children.Add(Text("HUD и прицел",12,"#515156",FontWeights.Normal));
            string[] items={"HUD","Прицел","Значки","Фон меню","Резервная копия","О программе"};
            string[] tops={"#FF9F43","#FF6B6B","#6DD36D","#7A8CFF","#B57BFF","#9AA0A8"},bottoms={"#F2711C","#E5372E","#27A843","#3B55E0","#8A3FE0","#6B7077"};
            for(int i=0;i<items.Length;i++) {
                var row=new StackPanel{Orientation=Orientation.Horizontal};
                row.Children.Add(new Squircle{Width=24,Height=24,Radius=6,Background=Gradient(tops[i],bottoms[i])});
                row.Children.Add(new TextBlock{Text=items[i],Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.Medium,Foreground=i==1?Brushes.White:Brush("#1D1D1F")});
                nav.Children.Add(new Squircle{Radius=10,Height=36,Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,i==0?16:2,0,0),Background=i==1?Brush("#0A7AFF"):null,Child=row});
            }
            var icons=(StackPanel)scene.FindName("Icons");
            for(int i=0;i<7;i++)icons.Children.Add(new Squircle{Width=52,Height=52,Radius=13,Margin=new Thickness(7,0,7,0),Background=Gradient(tops[i%6],bottoms[i%6]),
                Child=new TextBlock{Text="HПЗФРОF".Substring(i,1),Foreground=Brushes.White,FontSize=22,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}});
            return scene;
        }
        static LiquidGlass[] Glasses(FrameworkElement scene){return new[]{"Sidebar","Dock","Pill","Card"}.Select(n=>(LiquidGlass)scene.FindName(n)).ToArray();}

        static void Shots() {
            var scene=BuildScene();var window=Open(scene,"Liquid Glass demo");
            var scroll=(ScrollViewer)scene.FindName("Scroll");
            Console.WriteLine("lens active: "+String.Join(",",Glasses(scene).Select(g=>g.IsLensActive)));
            Save(window,"glass.png");
            scroll.ScrollToVerticalOffset(300);Pump(300);
            Save(window,"glass-scrolled.png");
            LiquidGlass.ForceFallback=true;Pump(300);
            Console.WriteLine("forced fallback, lens active: "+String.Join(",",Glasses(scene).Select(g=>g.IsLensActive)));
            Save(window,"glass-fallback.png");
            LiquidGlass.ForceFallback=false;Pump(300);
            // RenderTargetBitmap renders in software and skips ps_3_0 effects: it must still look right.
            window.UpdateLayout();
            var render=new RenderTargetBitmap((int)scene.ActualWidth,(int)scene.ActualHeight,96,96,PixelFormats.Pbgra32);render.Render(scene);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(render));
            using(var stream=File.Create(Path.Combine(output,"glass-rtb.png")))png.Save(stream);
            Console.WriteLine("saved "+Path.Combine(output,"glass-rtb.png"));
            // A sheet like Sheet.cs: nearly opaque glass over a layer that itself contains glass, springing in.
            var app=(FrameworkElement)scene.FindName("App");var layer=(Grid)scene.FindName("SheetLayer");
            var sheet=new LiquidGlass{Source=app,Radius=22,Tint=Color.FromArgb(232,250,250,252),BlurRadius=40,Refraction=14,Bezel=16,Saturation=1.4,Width=460,Height=300};
            sheet.Child=new StackPanel{Margin=new Thickness(26,22,26,22),Children={Text("Лист поверх окна",20,"#1D1D1F",FontWeights.Bold),Text("Источник листа — слой, в котором уже есть стекло.",13,"#515156",FontWeights.Normal)}};
            var shift=new TranslateTransform();var card=new Grid{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,RenderTransform=shift};card.Children.Add(sheet);
            layer.Children.Add(new Border{Background=Brush("#3D1A1C22")});layer.Children.Add(card);
            shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-90,0,TimeSpan.FromMilliseconds(300)));
            Pump(600);Save(window,"glass-sheet.png");
            layer.Children.Clear();
            window.Close();Pump(200);
            // 150 %: the same scene through a LayoutTransform.
            scene=BuildScene();scene.Width=860;scene.Height=580;scene.LayoutTransform=new ScaleTransform(1.5,1.5);
            window=Open(scene,"Liquid Glass demo 150 %");
            Save(window,"glass-150.png");
            window.Close();
        }

        // ---------- exactness: a neutral glass shows exactly what is behind it ----------
        static FrameworkElement Noise(int width,int height,int seed) {
            var random=new Random(seed);var canvas=new Canvas{Width=width,Height=height,Background=Brushes.White};
            for(int y=0;y<height;y+=14)for(int x=0;x<width;x+=14) {
                var block=new Rectangle{Width=14,Height=14,Fill=Brush(String.Format("#{0:X2}{1:X2}{2:X2}",random.Next(256),random.Next(256),random.Next(256)))};
                Canvas.SetLeft(block,x);Canvas.SetTop(block,y);canvas.Children.Add(block);
            }
            return canvas;
        }
        // Mean and maximum channel difference inside the glass between "cover and glass shown" and "neither shown":
        // equal pixels can then only come from the glass painting its Source at the right place.
        static UIElement cover;
        static void Compare(Window window,LiquidGlass glass,string what) {
            const double inset=22; // past the rim, the inner glow and the corners
            Pump(250);
            cover.Visibility=Visibility.Visible;
            using(var with=Grab(window)) {
                cover.Visibility=Visibility.Hidden;glass.Visibility=Visibility.Hidden;
                using(var without=Grab(window)) {
                    glass.Visibility=Visibility.Visible;
                    Box box;GetWindowRect(new WindowInteropHelper(window).Handle,out box);
                    Point a=glass.PointToScreen(new Point(inset,inset)),b=glass.PointToScreen(new Point(glass.ActualWidth-inset,glass.ActualHeight-inset));
                    int x0=Math.Max(0,(int)Math.Ceiling(a.X)-box.L),y0=Math.Max(0,(int)Math.Ceiling(a.Y)-box.T);
                    int x1=Math.Min(with.Width,(int)b.X-box.L),y1=Math.Min(with.Height,(int)b.Y-box.T);
                    double sum=0;int max=0,count=0,off=0;
                    for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++) {
                        var p=with.GetPixel(x,y);var q=without.GetPixel(x,y);
                        int d=Math.Max(Math.Abs(p.R-q.R),Math.Max(Math.Abs(p.G-q.G),Math.Abs(p.B-q.B)));
                        sum+=d;max=Math.Max(max,d);count++;if(d>8)off++;
                    }
                    double mean=count==0?999:sum/count,share=count==0?1:(double)off/count;
                    bool ok=count>1000&&mean<2.5&&share<0.02;
                    if(!ok){failures++;with.Save(Path.Combine(output,"fail-"+failures+"-with.png"));without.Save(Path.Combine(output,"fail-"+failures+"-without.png"));}
                    Console.WriteLine(String.Format("{0} {1}: mean diff {2:F2}, max {3}, pixels off by more than 8: {4:P2} of {5}, lens {6}",ok?"ok  ":"FAIL",what,mean,max,share,count,glass.IsLensActive));
                }
            }
            Pump(150);
        }
        static void Check() {
            var inner=(Canvas)Noise(560,1400,7);inner.Margin=new Thickness(20,10,0,0);
            var scroll=new ScrollViewer{Width=620,Height=460,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,Content=new StackPanel{Children={inner}},HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(30,20,0,0)};
            var source=new Grid{Background=Brushes.White,Children={scroll}};
            var glass=new LiquidGlass{Source=source,Width=300,Height=200,Radius=20,BlurRadius=0,Tint=Colors.Transparent,Saturation=1,Refraction=0,Clarity=0,ShadowEnabled=false,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(100,80,0,0)};
            var move=new TranslateTransform();var holder=new Grid{RenderTransform=move,Children={glass}};
            cover=new Rectangle{Fill=Brushes.Magenta,Visibility=Visibility.Hidden};
            var stage=new Grid{Width=700,Height=500,Children={source,cover,holder},ClipToBounds=true};
            var window=Open(stage,"Liquid Glass check");
            foreach(bool fallback in new[]{false,true}) {
                LiquidGlass.ForceFallback=fallback;Pump(200);
                string tag=fallback?"[fallback] ":"[lens] ";
                glass.Source=source;scroll.ScrollToTop();move.X=0;move.Y=0;glass.Width=300;glass.Margin=new Thickness(100,80,0,0);source.RenderTransform=null;stage.LayoutTransform=Transform.Identity;
                Compare(window,glass,tag+"at rest");
                scroll.ScrollToVerticalOffset(137);Compare(window,glass,tag+"source scrolled inside");
                glass.Source=inner;Compare(window,glass,tag+"source = scrolled child with margin");
                scroll.ScrollToVerticalOffset(251);Compare(window,glass,tag+"scrolled again (mapping must follow)");
                glass.Source=source;
                move.X=83;move.Y=41;Compare(window,glass,tag+"ancestor TranslateTransform set (no layout pass)");
                move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(83,17,TimeSpan.FromMilliseconds(250)));Pump(450);Compare(window,glass,tag+"ancestor transform animated");
                move.BeginAnimation(TranslateTransform.XProperty,null);move.X=0;move.Y=0;
                var slide=new TranslateTransform();source.RenderTransform=slide;Pump(100);slide.X=-29;slide.Y=13;Compare(window,glass,tag+"new RenderTransform on the source, moved later");
                source.RenderTransform=null;
                var own=new TranslateTransform();glass.RenderTransform=own;Pump(100);own.X=57;own.Y=23;Compare(window,glass,tag+"new RenderTransform on the glass itself, moved later");
                glass.RenderTransform=null;
                glass.Margin=new Thickness(211,173,0,0);glass.Width=366;Compare(window,glass,tag+"moved and resized by layout");
                glass.Margin=new Thickness(-120,60,0,0);Compare(window,glass,tag+"partly outside the window");
                glass.Margin=new Thickness(100,80,0,0);glass.Width=300;
                stage.LayoutTransform=new ScaleTransform(1.5,1.5);Compare(window,glass,tag+"150 % LayoutTransform");
                stage.LayoutTransform=Transform.Identity;
                glass.Visibility=Visibility.Collapsed;scroll.ScrollToVerticalOffset(60);glass.Margin=new Thickness(60,120,0,0);Pump(150);glass.Visibility=Visibility.Visible;Compare(window,glass,tag+"shown again after being collapsed");
            }
            LiquidGlass.ForceFallback=false;

            // missing and damaged shader files must only switch to the fallback
            string good=LiquidGlass.ShaderPath,bad=Path.Combine(output,"broken.ps");
            File.WriteAllBytes(bad,new byte[]{1,2,3,4,5,6,7,8,9,10,11,12});
            foreach(string path in new[]{Path.Combine(output,"no-such.ps"),bad,null}) {
                LiquidGlass.ShaderPath=path;Pump(200);
                Expect(!glass.IsLensActive,"shader path "+(path==null?"null":Path.GetFileName(path))+" -> fallback");
                Compare(window,glass,"[shader "+(path==null?"null":Path.GetFileName(path))+"]");
            }
            // correct header and end tokens, nonsense in between: WPF reports it from the render thread
            File.WriteAllBytes(bad,new byte[]{0,3,255,255, 1,2,3,4, 5,6,7,8, 255,255,0,0});
            LiquidGlass.ShaderPath=bad;Pump(900);
            Console.WriteLine("garbage bytecode with valid tokens: lens active afterwards "+glass.IsLensActive);
            Compare(window,glass,"[shader with garbage body]");
            LiquidGlass.ShaderPath=good;Pump(300);
            Expect(glass.IsLensActive,"good shader again -> lens");
            // a source that contains the glass must not recurse
            glass.Source=stage;Pump(300);Expect(true,"source containing the glass did not throw");
            glass.Source=null;Pump(200);Expect(true,"no source did not throw");
            // control: the comparison must notice a glass that does not repaint its source
            int before=failures;Compare(window,glass,"CONTROL (must FAIL, glass has no Source)");
            bool noticed=failures==before+1;
            if(noticed){File.Delete(Path.Combine(output,"fail-"+failures+"-with.png"));File.Delete(Path.Combine(output,"fail-"+failures+"-without.png"));}
            File.Delete(bad);failures=before;Expect(noticed,"the comparison detects a wrong picture");
            window.Close();
            Extras();
        }

        // ---------- XAML, hit testing, RenderTargetBitmap, geometry ----------
        static byte[] Render(FrameworkElement element,int width,int height) {
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(element);
            var pixels=new byte[width*height*4];bitmap.CopyPixels(pixels,width*4,0);return pixels;
        }
        const string Page=@"
<Grid xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:f='urn:forts-setup' Width='400' Height='300'>
  <Grid x:Name='Behind' Background='#FF3C78D8'><Button x:Name='Under' Content='under'/></Grid>
  <f:LiquidGlass x:Name='Glass' Source='{Binding ElementName=Behind}' Width='240' Height='120' Radius='40' Tint='#40FFFFFF' BlurRadius='12'
                 Refraction='30' Bezel='18' Saturation='1.3' FallbackFill='White' ShadowEnabled='False' Clarity='0.2' Dispersion='0.05'>
    <Button x:Name='Inside' Content='inside' Width='60' Height='30'/>
  </f:LiquidGlass>
  <f:Squircle x:Name='Box' Width='60' Height='60' Radius='20' ClipChild='True' BorderBrush='Red' BorderThickness='3' Padding='1' HorizontalAlignment='Left' VerticalAlignment='Top'>
    <f:Squircle.Background><SolidColorBrush Color='Lime'/></f:Squircle.Background>
    <Border Background='Black' Margin='-4'/>
  </f:Squircle>
</Grid>";

        static void Extras() {
            var page=(Grid)XamlReader.Parse(Page);
            var window=Open(page,"Liquid Glass extras");
            var glass=(LiquidGlass)page.FindName("Glass");var behind=(Grid)page.FindName("Behind");var box=(Squircle)page.FindName("Box");
            Expect(glass.Source==behind&&glass.Radius==40&&glass.Bezel==18&&!glass.ShadowEnabled&&glass.Dispersion==0.05&&box.ClipChild&&box.BorderThickness==3,"XAML sets the properties");
            // the glass spans (80,90)-(320,210) of the page
            Func<double,double,object> hit=(x,y)=>{var h=page.InputHitTest(new Point(x,y)) as DependencyObject;while(h!=null&&!(h is LiquidGlass)&&!(h is Button))h=VisualTreeHelper.GetParent(h);return h;};
            Expect(hit(200,100)==glass,"a click on the glass does not reach the content behind");
            Expect(hit(82,92)==page.FindName("Under"),"a click outside the rounded corner reaches the content behind");
            Expect(hit(200,150)==page.FindName("Inside"),"the child takes its own clicks");
            Expect(glass.IsLensActive,"lens active before the software render");
            var lens=Render(page,400,300);
            LiquidGlass.ForceFallback=true;Pump(300);var fallback=Render(page,400,300);LiquidGlass.ForceFallback=false;Pump(200);
            int different=0,dark=0,largest=0;
            for(int y=90;y<210;y++)for(int x=80;x<320;x++) {
                int i=(y*400+x)*4;int d=Math.Max(Math.Abs(lens[i]-fallback[i]),Math.Max(Math.Abs(lens[i+1]-fallback[i+1]),Math.Abs(lens[i+2]-fallback[i+2])));
                largest=Math.Max(largest,d);if(d>24)different++;
                bool inButton=x>=168&&x<232&&y>=133&&y<167;
                if(!inButton&&lens[i]+lens[i+1]+lens[i+2]<150)dark++;
            }
            int centre=(110*400+200)*4;
            Console.WriteLine(String.Format("RenderTargetBitmap: centre BGRA {0},{1},{2},{3}; vs forced fallback: max diff {4}, pixels over 24: {5}; dark pixels {6}",lens[centre],lens[centre+1],lens[centre+2],lens[centre+3],largest,different,dark));
            Expect(dark==0&&lens[centre+3]==255&&different<400,"RenderTargetBitmap of the lens glass looks like the fallback, nothing black");
            // Squircle at (0,0)-(60,60): border red, oversized black child clipped inside the border, corner empty
            Func<int,int,string> at=(x,y)=>{int i=(y*400+x)*4;return String.Format("{0:X2}{1:X2}{2:X2}",lens[i+2],lens[i+1],lens[i]);};
            Console.WriteLine("Squircle pixels: corner "+at(2,2)+", border "+at(30,1)+", centre "+at(30,30));
            Expect(at(2,2)!="000000"&&at(2,2)!="FF0000"&&at(2,2)!="00FF00","ClipChild and the outline leave the corner empty");
            Expect(at(30,1)=="FF0000"&&at(30,30)=="000000","border stays on top, child fills the inside");
            window.Close();
            Outline();
        }
        // The vector outline (Squircle.Geometry) against the superellipse the shader draws for the same radius.
        static void Outline() {
            double worst=0;
            foreach(var item in new[]{new[]{240.0,120,24},new[]{520.0,72,100},new[]{232.0,660,22},new[]{250.0,170,30},new[]{200.0,64,26},new[]{80.0,80,40},new[]{300.0,200,60},new[]{400.0,300,140},new[]{240.0,52,26}}) {
                double w=item[0],h=item[1],half=Math.Min(w,h)/2,radius=Math.Min(item[2],half);
                double smooth=Math.Max(0,Math.Min(1,(half/radius-1)/0.6)),r=Math.Min(half,radius*(1+0.25*smooth)),n=2+0.6*smooth;
                var outline=Squircle.Geometry(new Rect(0,0,w,h),radius);var flat=outline.GetFlattenedPathGeometry(0.005,ToleranceType.Absolute);
                double max=0;int points=0;
                foreach(var figure in flat.Figures)foreach(var segment in figure.Segments) {
                    var line=segment as LineSegment;var poly=segment as PolyLineSegment;
                    foreach(Point p in poly!=null?(IEnumerable<Point>)poly.Points:new[]{line.Point}) {
                        double qx=Math.Abs(p.X-w/2)-w/2+r,qy=Math.Abs(p.Y-h/2)-h/2+r;
                        double d=Math.Pow(Math.Pow(Math.Max(qx,0),n)+Math.Pow(Math.Max(qy,0),n),1/n)+Math.Min(Math.Max(qx,qy),0)-r;
                        max=Math.Max(max,Math.Abs(d));points++;
                    }
                }
                var bounds=outline.Bounds;
                Console.WriteLine(String.Format("outline {0}x{1} r{2}: max distance to the shader shape {3:F2} DIP over {4} points",w,h,item[2],max,points));
                worst=Math.Max(worst,max);
                Expect(Math.Abs(bounds.Width-w)<0.01&&Math.Abs(bounds.Height-h)<0.01,"outline fills the rectangle");
            }
            Console.WriteLine(String.Format("worst outline distance {0:F2} DIP",worst));
        }
        static void Expect(bool value,string what){if(!value)failures++;Console.WriteLine((value?"ok   ":"FAIL ")+what);}

        // ---------- idle ----------
        static void Idle() {
            var scene=BuildScene();var window=Open(scene,"Liquid Glass idle");
            Pump(1500);
            double with=Cpu(window,"glass visible");
            foreach(var glass in Glasses(scene))glass.Visibility=Visibility.Collapsed;
            Pump(800);
            double without=Cpu(window,"glass collapsed");
            Expect(with<=without+0.25,"idle CPU with glass is not above the baseline by more than 250 ms per 6 s");
            // positive control and cost figure: something keeps moving behind the glass
            var dot=new Rectangle{Width=60,Height=60,Fill=Brushes.Red,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
            var slide=new TranslateTransform();dot.RenderTransform=slide;((Grid)scene.FindName("Behind")).Children.Add(dot);
            slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,900,TimeSpan.FromSeconds(1)){RepeatBehavior=RepeatBehavior.Forever,AutoReverse=true});
            Cpu(window,"animation behind, glass collapsed");
            foreach(var glass in Glasses(scene))glass.Visibility=Visibility.Visible;
            Pump(500);Cpu(window,"animation behind, 4 glasses visible");
            window.Close();
        }
        static double Cpu(Window window,string what) {
            int layouts=0;EventHandler count=(s,e)=>layouts++;
            window.LayoutUpdated+=count;
            var process=Process.GetCurrentProcess();
            var before=process.TotalProcessorTime;var watch=Stopwatch.StartNew();
            Pump(6000);
            process.Refresh();double seconds=(process.TotalProcessorTime-before).TotalSeconds;
            window.LayoutUpdated-=count;
            Console.WriteLine(String.Format("idle, {0}: {1:F3} s CPU in {2:F1} s, LayoutUpdated raised {3} times",what,seconds,watch.Elapsed.TotalSeconds,layouts));
            return seconds;
        }
    }
}
