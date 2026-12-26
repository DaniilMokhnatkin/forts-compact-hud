using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FortsSetup;

static class StudioTests {
    static int checks;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;Console.WriteLine("PASS "+name);}
    static void Pump(int ms){var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);}
    static void Wait(Func<bool> predicate){var watch=Stopwatch.StartNew();while(!predicate()){if(watch.ElapsedMilliseconds>20000)throw new TimeoutException("UI task timed out");Pump(10);}}
    static void Render(Window window,string file){window.UpdateLayout();var b=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);b.Render(window);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));using(var s=File.Create(file))png.Save(s);}
    // Sheets live inside the main window, so their picture is the window with the sheet settled over it.
    static void Render(SheetView sheet,string file){Pump(650);Render(sheet.OwnerWindow,file);}
    [STAThread] public static int Main(string[] args){
        string root=Path.GetFullPath(args[0]),game=Path.Combine(root,"build","studio-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(game,@"data\ui\screens"));
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};WindowController c=null;
        try {
            File.WriteAllText(Path.Combine(game,"Forts.exe"),"fixture");
            foreach(string name in new[]{"hud.lua","transaction.lua"})File.Copy(Path.Combine(root,"original",name),Path.Combine(game,@"data\ui\screens",name));
            File.Copy(Path.Combine(root,"original","uisprites.lua"),Path.Combine(game,@"data\ui\uisprites.lua"));
            Directory.CreateDirectory(Path.Combine(game,@"data\ui\textures"));foreach(string name in new[]{"mouse_target.dds","mouse_target_painted.dds"})File.Copy(Path.Combine(root,@"textures\vanilla",name),Path.Combine(game,@"data\ui\textures",name));
            var prefs=new Preferences(Path.Combine(game,"profiles"));
            var store=StudioStore.Open(prefs);
            store.State.Theme="light";store.State.Stars.Add("aim/cross");store.Save();
            for(int i=1;i<=27;i++)store.Record("HUD "+i);
            store=StudioStore.Open(prefs);
            Check(store.State.Theme=="light"&&store.State.Stars.Single()=="aim/cross"&&store.State.Log.Count==25&&store.State.Log.First().EndsWith("HUD 27"),"appearance, favorites and the latest 25 changes persist");
            var pack=Path.Combine(root,"setup");
            c=new WindowController(pack,game,"en",true,null,prefs);
            c.Window.Show();Wait(()=>c.Ready!=null&&c.Ready.IsCompleted);Pump(150);
            Action<string> shot=id=>{Pump(200);Render(c.Window,Path.Combine(root,"build","studio-"+id+".png"));};
            shot("light");
            var next=c.UI<Button>("InstallBtn");
            foreach(string page in new[]{"CrossPage","CursorPage","IconsPage","BackgroundPage"}){
                Check(next.Content.ToString()=="Next"&&next.IsEnabled,"Next available before "+page);
                next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(100);
                Check(c.Page==page,"wizard opens "+page);
            }
            c.UI<Slider>("BuildTimerScale").Value=135;
            var accepted=WindowController.Plan(c.Pending(c.Selection()));
            Check(accepted.Hud&&accepted.Crosshair!=null&&accepted.Timers["build_timer"]==135&&next.Content.ToString()=="Install","late timer edits retain accepted defaults");
            c.UI<Slider>("BuildTimerScale").Value=100;
            c.UI<RadioButton>("NavHud").IsChecked=true;Pump(100);
            c.SelectLayout("tactical");var o=c.Selection();o.Customization.Hue=90;o.Customization.Background=50;
            o.Customization.Resources="center";o.Timers["build_timer"]=135;o.Timers["reload_timer"]=0;
            o.MenuBackgroundSource=BackgroundImage.Encode(BackgroundImage.PresetFile(Path.Combine(pack,@"app\assets"),BackgroundImage.PresetIds.First(),false));
            o.MenuCrop=new[]{0,0,960,540};
            o.CursorSources["mouse_normal.dds"]=new CursorSource{Png=File.ReadAllBytes(Path.Combine(pack,@"app\assets\scene.png")),HotX=8,HotY=6};
            string file=store.PathFor("Лига 2.0");
            store.Export(file,o);
            using(var zip=ZipFile.OpenRead(file))
            using(var meta=new StreamReader(zip.GetEntry("settings.json").Open()))
                Check(zip.Entries.Count==3&&meta.ReadToEnd().Contains("\"GamePath\":null"),"only profile, cursor and background are exported");
            var read=store.Import(file);
            Check(read.Customization.Hue==90&&read.Timers["build_timer"]==135&&read.Timers["reload_timer"]==0&&read.CursorSources["mouse_normal.dds"].HotX==8&&read.MenuCrop.SequenceEqual(o.MenuCrop)&&read.MenuBackgroundSource.SequenceEqual(o.MenuBackgroundSource),"profile restores HUD, timers, original image, crop and hotspot");
            c.LoadSelection(read);Pump(200);Check(c.UI<Viewbox>("LiveHost").IsVisible,"a gallery fetch cannot hide the selected preview");shot("live");
            c.Library();shot("profiles");SheetView.OpenSheets(c.Window).Single().Close();Pump(100);
            c.Window.Width=900;c.Window.Height=570;Pump(200);
            var small=new CustomizationDialog(c.Window,o.Customization,"tactical",true,Path.Combine(pack,@"app\assets"));
            small.Show();shot("custom-small");small.Close();Pump(100);
            var changes=c.Pending(c.Selection());var panel=new ReviewSheet(c.Window,true,changes);
            panel.Show();shot("review-light");
            var button=panel.Confirm;
            var at=button.TranslatePoint(new Point(button.ActualWidth,button.ActualHeight),c.Window);
            Check(button.IsVisible&&at.X<c.Window.ActualWidth-24&&at.Y<c.Window.ActualHeight-24,"review action fits with clearance in a small window");panel.Close();Pump(100);
            var bad=Path.Combine(game,"bad.zip");
            using(var zip=ZipFile.Open(bad,ZipArchiveMode.Create))zip.CreateEntry("../settings.json");
            bool rejected=false;try{store.Import(bad);}catch(InvalidDataException){rejected=true;}
            Check(rejected&&!File.Exists(Path.Combine(game,"settings.json")),"import rejects a parent path");
            c.SelectLayout("zors");c.SelectCursor("tahoe");
            changes=c.Pending(c.Selection());foreach(var change in changes)change.Enabled=change.Page=="HudPage";
            var plan=WindowController.Plan(changes);var engine=new Engine(pack);
            string target=Path.Combine(game,Engine.CrossFiles[0]),prior=Engine.Hash(target);
            engine.Install(game,plan,null);
            Check(engine.Status(game).Layout=="zors"&&Engine.Hash(target)==prior&&!File.Exists(Path.Combine(game,Engine.CursorFiles[0])),"unchecked reticle and pointer are not replaced by bundled art");
            engine.Restore(game,null);Console.WriteLine(checks+" STUDIO CHECKS PASSED");return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{if(c!=null)c.Window.Close();app.Shutdown();if(game.StartsWith(Path.Combine(root,"build","studio-test-"),StringComparison.OrdinalIgnoreCase))Directory.Delete(game,true);}
    }
}
