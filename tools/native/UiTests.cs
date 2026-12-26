using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FortsSetup;

static class NativeUiTests {
    static int checks;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;Console.WriteLine("PASS "+name);}
    static void Pump(int ms){var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);}
    static void Wait(Func<bool> predicate){var watch=Stopwatch.StartNew();while(!predicate()){if(watch.ElapsedMilliseconds>20000)throw new TimeoutException("UI task timed out");Pump(10);}}
    static void Render(Window window,string file){window.UpdateLayout();var b=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);b.Render(window);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));using(var s=File.Create(file))png.Save(s);}
    // Sheets live inside the main window, so their picture is the window with the sheet settled over it.
    static void Render(SheetView sheet,string file){Pump(650);Render(sheet.OwnerWindow,file);}
    static void ConfirmReview(WindowController c,string file=null){
        c.Window.Dispatcher.BeginInvoke(new Action(()=>{
            var panel=SheetView.OpenSheets(c.Window).OfType<ReviewSheet>().Single();
            Check(panel.Changes.Count>0,"review is shown before any write");
            if(file!=null)Render(panel,file);
            panel.Confirm.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        }));
        c.UI<Button>("ReviewBtn").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }
    [STAThread] public static int Main(string[] args){
        string root=Path.GetFullPath(args[0]),game=Path.Combine(root,"build","native-ui-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(game,@"data\ui\screens"));
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};WindowController c=null;
        try {
            File.WriteAllText(Path.Combine(game,"Forts.exe"),"fixture");
            foreach(string name in new[]{"hud.lua","transaction.lua"})File.Copy(Path.Combine(root,"original",name),Path.Combine(game,@"data\ui\screens",name));
            File.Copy(Path.Combine(root,"original","uisprites.lua"),Path.Combine(game,@"data\ui\uisprites.lua"));
            Directory.CreateDirectory(Path.Combine(game,@"data\ui\textures"));foreach(string name in new[]{"mouse_target.dds","mouse_target_painted.dds"})File.Copy(Path.Combine(root,@"textures\vanilla",name),Path.Combine(game,@"data\ui\textures",name));
            var engine=new Engine(Path.Combine(root,"setup"));engine.Install(game,new Options{Hud=true,Layout="zors"},null);
            c=new WindowController(Path.Combine(root,"setup"),game,"ru",false);c.Window.Show();Wait(()=>c.Ready!=null&&c.Ready.IsCompleted);Pump(100);
            Check(c.Installed.Layout=="zors","fixture really has Zors installed");
            Check(c.UI<Panel>("LayoutPicker").Children.OfType<RadioButton>().Single(b=>InGame.GetIs(b)).Tag.Equals("zors")&&c.Page=="HudPage","the installed HUD is marked and the window opens on the first section");
            {var next=c.UI<Button>("InstallBtn");var prev=c.UI<Button>("BackBtn");string hudBefore=Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"));
             Check(next.Content.ToString()=="Далее"&&next.ActualWidth<=115&&!c.UI<Button>("ReviewBtn").IsVisible&&prev.Visibility!=Visibility.Visible,"compact Next on the first step, no review or Back");
             foreach(string nav in new[]{"NavCross","NavCursor","NavIcons"})c.UI<RadioButton>(nav).IsChecked=true;
             Check(c.Page=="IconsPage"&&prev.Visibility==Visibility.Visible,"navigation visits all selected tabs without installing");
             c.UI<CheckBox>("BuildTimerSwitch").IsChecked=false;
             var plan=WindowController.Plan(c.Pending(c.Selection()));
             Check(plan.Timers.Count==1&&plan.Timers["build_timer"]==0&&!plan.Hud&&plan.Crosshair==null&&plan.Cursor==null&&!plan.SkipIntro.HasValue&&plan.Icons.Count==0,"timer-only review skips all unrelated files");
             Pump(40);c.Undo();Check(c.Selection().Timers["build_timer"]==100,"undo restores timer");
             Check(Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"))==hudBefore,"walking through the sections installs nothing");
             prev.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));Pump(30);
             Check(c.Page=="CursorPage","Back returns to the previous section");
             c.UI<RadioButton>("NavHud").IsChecked=true;Pump(30);}
            Check(c.Layout=="compact"&&c.Theme.Current=="default","startup stays Compact/neutral even with Zors installed");
            Check(c.Window.OwnedWindows.Count==0,"startup does not open gallery");
            double normalWidth=c.Window.ActualWidth,normalHeight=c.Window.ActualHeight,normalLeft=c.Window.Left,normalTop=c.Window.Top;
            foreach(string nav in new[]{"NavHud","NavCross","NavCursor","NavIcons","NavBackground","NavBackup","NavAbout"}){c.UI<RadioButton>(nav).IsChecked=true;Pump(500);var scroll=(ScrollViewer)c.Window.FindName((string)c.UI<RadioButton>(nav).Tag);Check(scroll.ScrollableHeight<0.5,nav+" fits without unnecessary scrolling at the normal window size (overflow: "+scroll.ScrollableHeight+")");Check(Math.Abs(c.Window.ActualWidth-normalWidth)<1&&Math.Abs(c.Window.ActualHeight-normalHeight)<1&&Math.Abs(c.Window.Left-normalLeft)<1&&Math.Abs(c.Window.Top-normalTop)<1,nav+" keeps the window size and position fixed");}
            c.UI<RadioButton>("NavHud").IsChecked=true;Pump(50);

            c.UI<RadioButton>("NavCross").IsChecked=true;Pump(400);c.Window.Height=600;Pump(100);c.UI<ScrollViewer>("CrossPage").ScrollToEnd();Pump(60);c.Window.UpdateLayout();
            var crossSize=c.UI<Grid>("SizeControls");var footer=c.UI<Border>("FooterRule");
            double controlsBottom=crossSize.TranslatePoint(new Point(0,crossSize.ActualHeight),c.Window).Y;
            double footerTop=footer.TranslatePoint(new Point(0,0),c.Window).Y;
            Check(controlsBottom<=footerTop,"crosshair size controls remain above the footer in a short window");
            c.Window.Height=780;c.UI<RadioButton>("NavHud").IsChecked=true;Pump(60);
            c.UI<RadioButton>("NavBackground").IsChecked=true;
            Check(c.UI<ScrollViewer>("BackgroundPage").Visibility==Visibility.Visible&&!c.UI<Button>("InstallBtn").IsEnabled,"background page starts without a pending operation");
            Check(c.UI<Panel>("BackgroundPresets").Children.Count==3,"three built-in background sets are available");
            foreach(string id in BackgroundImage.PresetIds){
                c.UI<Panel>("BackgroundPresets").Children.OfType<Button>().Single(button=>(string)button.Tag==id).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));var choice=c.Selection();
                Check(choice.MenuBackground.SequenceEqual(BackgroundImage.Encode(BackgroundImage.PresetFile(Path.Combine(root,@"setup\app\assets"),id,false)))&&choice.ScreensBackground.SequenceEqual(BackgroundImage.Encode(BackgroundImage.PresetFile(Path.Combine(root,@"setup\app\assets"),id,true))),id+" selects the bundled main and other-screen art without a file picker");
            }
            Pump(300);Render(c.Window,Path.Combine(root,@"build\native-background-presets.png"));
            var originalBackground=c.Selection().MenuBackground;
            var originalScreens=c.Selection().ScreensBackground;
            Check(c.UI<Button>("CropMenuBackground").IsEnabled&&c.UI<Button>("CropScreensBackground").IsEnabled,"both selected background slots can be cropped");
            var editor=new BackgroundCropDialog(c.Window,originalBackground,false);editor.Show();Pump(100);
            int initialWidth=editor.Frame.Width;editor.ZoomIn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(editor.Frame.Width<initialWidth,"plus button zooms into the image");
            editor.ZoomOut.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(editor.Frame.Width==initialWidth,"minus button zooms back out");
            editor.SetZoom(2);var beforeResize=editor.Frame;
            editor.ResizeFrame(3,new Point(410,230));
            Check(editor.Frame.Width<beforeResize.Width&&editor.Frame.X==beforeResize.X&&editor.Frame.Y==beforeResize.Y,"dragging the bottom-right handle resizes the 16:9 frame around the opposite corner");
            editor.SetZoom(2);var beforeDrag=editor.Frame;
            editor.MoveFrame(-80,-60);Check(editor.Frame.X<beforeDrag.X&&editor.Frame.Y<beforeDrag.Y,"dragging moves the crop frame across the original image");
            editor.MoveFrame(10000,10000);Pump(80);
            var selectedFrame=editor.Frame;
            Check(selectedFrame.X>0&&selectedFrame.Y>0,"crop editor supports zoom and horizontal and vertical positioning");
            Render(editor,Path.Combine(root,@"build\native-background-crop.png"));editor.Close();
            c.ApplyBackgroundCrop(false,selectedFrame);
            Check(c.Selection().MenuBackground.SequenceEqual(BackgroundImage.Crop(originalBackground,selectedFrame))&&c.Selection().ScreensBackground==originalScreens,"cropping main menu keeps the other screen untouched");
            Check(c.Selection().MenuBackgroundSource==originalBackground&&c.Selection().MenuCrop.Length==4,"crop keeps the original and editable frame");
            var cropLanguage=new WindowController(Path.Combine(root,"setup"),game,"en",true,c.Selection());cropLanguage.Window.Show();Wait(()=>cropLanguage.Ready!=null&&cropLanguage.Ready.IsCompleted);
            Check(cropLanguage.Selection().MenuBackgroundSource==originalBackground&&cropLanguage.Selection().MenuCrop.SequenceEqual(c.Selection().MenuCrop),"original and crop survive a language switch");
            cropLanguage.ApplyBackgroundCrop(false,null);Check(cropLanguage.Selection().MenuBackground==originalBackground,"full image can be restored after cropping");cropLanguage.Window.Close();
            c.ApplyBackgroundCrop(false,null);Check(c.Selection().MenuBackground==originalBackground,"keeping the full image restores the original bytes");
            Check(!c.Selection().BackgroundLogo,"Forts logo is off by default so existing artwork is not duplicated");
            c.UI<CheckBox>("BackgroundLogoSwitch").IsChecked=true;c.UI<CheckBox>("BackgroundLogoSwitch").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            var selectedImage=(BitmapSource)c.UI<Image>("MenuBackgroundPreview").Source;
            var logoPreview=new byte[selectedImage.PixelWidth*selectedImage.PixelHeight*4];selectedImage.CopyPixels(logoPreview,selectedImage.PixelWidth*4,0);
            Check(!logoPreview.SequenceEqual(c.Selection().MenuBackground.Skip(128)),"main-menu preview includes the selected Forts logo");
            c.UI<CheckBox>("BackgroundLogoSwitch").IsChecked=false;c.UI<CheckBox>("BackgroundLogoSwitch").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            ((BitmapSource)c.UI<Image>("MenuBackgroundPreview").Source).CopyPixels(logoPreview,selectedImage.PixelWidth*4,0);
            Check(logoPreview.SequenceEqual(c.Selection().MenuBackground.Skip(128)),"disabling the logo returns the clean image without changing the source");
            c.Window.Height=600;c.Window.UpdateLayout();var backgroundPage=c.UI<ScrollViewer>("BackgroundPage");backgroundPage.ScrollToEnd();Pump(60);
            double resetBottom=c.UI<CheckBox>("RestoreBackgroundSwitch").TranslatePoint(new Point(0,c.UI<CheckBox>("RestoreBackgroundSwitch").ActualHeight),backgroundPage).Y;
            Check(backgroundPage.ScrollableHeight>0&&resetBottom>0&&resetBottom<=backgroundPage.ActualHeight,"background restore remains reachable in a short window");
            c.Window.Height=780;backgroundPage.ScrollToHome();Pump(60);
            var background=BackgroundImage.Encode(Path.Combine(root,@"setup\app\assets\scene.png"));
            c.SetBackground(false,background,"scene.png");
            Check(c.UI<Button>("InstallBtn").IsEnabled&&c.Selection().MenuBackground==background&&c.UI<Image>("MenuBackgroundPreview").Source!=null,"selected background enables installation and shows converted preview");
            Pump(300);Render(c.Window,Path.Combine(root,@"build\native-background.png"));
            c.SetBackground(true,background,"clean.png");
            var preserved=new WindowController(Path.Combine(root,"setup"),game,"en",true,c.Selection());
            preserved.Window.Show();Wait(()=>preserved.Ready!=null&&preserved.Ready.IsCompleted);
            preserved.UI<RadioButton>("NavBackground").IsChecked=true;
            Check(preserved.Selection().MenuBackground==background&&preserved.Selection().ScreensBackground==background&&preserved.UI<TextBlock>("MenuBackgroundName").Text=="Selected image","language change preserves both selected images");
            Check(!preserved.Selection().BackgroundLogo,"language change preserves the logo switch");
            preserved.UI<CheckBox>("BuildTimerSwitch").IsChecked=false;
            var fastTimer=WindowController.Plan(preserved.Pending(preserved.Selection()));
            Check(fastTimer.Timers.Count==1&&!fastTimer.Hud&&fastTimer.MenuBackground==null&&fastTimer.ScreensBackground==null,"a direct timer edit does not install previously saved artwork");
            preserved.UI<CheckBox>("BuildTimerSwitch").IsChecked=true;
            preserved.UI<CheckBox>("BackgroundLogoSwitch").IsChecked=true;preserved.UI<CheckBox>("BackgroundLogoSwitch").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Pump(50);Render(preserved.Window,Path.Combine(root,@"build\native-background-en.png"));
            string hudBeforeBackground=Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"));
            ConfirmReview(preserved);
            Wait(()=>preserved.UI<Button>("DoneBtn").Visibility==Visibility.Visible);
            Check(preserved.UI<TextBlock>("WorkTitle").Text=="Done"&&Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"))==hudBeforeBackground&&engine.Status(game).MenuBackground,"background page installs only art even with HUD selected elsewhere");
            Check(File.ReadAllBytes(Path.Combine(game,@"data\ui\textures\menu_backgrounds\base\FE-MainMenu-BG.dds")).SequenceEqual(BackgroundTexture.Prepare(BackgroundImage.AddLogo(background,Path.Combine(root,@"setup\payload\backgrounds\forts-logo.png"))))&&File.ReadAllBytes(Path.Combine(game,@"data\ui\textures\menu_backgrounds\base\FE-AllScreens-BG.dds")).SequenceEqual(BackgroundTexture.Prepare(background)),"installed backgrounds compensate Forts overscan after logo composition");
            preserved.UI<Button>("BackBtn").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Wait(()=>preserved.Ready.IsCompleted);
            Check(preserved.Page=="BackgroundPage"&&preserved.UI<Button>("BackBtn").Visibility==Visibility.Visible&&preserved.UI<StackPanel>("Nav").IsEnabled,"Back returns to background settings after applying the image");
            preserved.Window.Close();
            c.SetBackground(false,null,null);c.SetBackground(true,null,null);
            Check(!c.UI<Button>("InstallBtn").IsEnabled&&c.UI<Image>("MenuBackgroundPreview").Source==null,"clearing choices leaves installed files unchanged");
            c.UI<RadioButton>("NavHud").IsChecked=true;

            Wait(()=>c.UI<TextBlock>("PhotoCount").Text=="1 / 4");
            var firstPhoto=c.UI<System.Windows.Controls.Border>("HudShot").Background;
            c.UI<Button>("PhotoNext").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Wait(()=>c.UI<TextBlock>("PhotoCount").Text=="2 / 4"&&!Object.ReferenceEquals(firstPhoto,c.UI<System.Windows.Controls.Border>("HudShot").Background));
            Check(((SolidColorBrush)c.UI<Border>("PhotosBox").Background).Color.A==255,"gallery navigation has an opaque readable background");
            c.Window.UpdateLayout();
            Check(c.UI<Border>("PhotosBox").TranslatePoint(new Point(0,0),c.UI<Border>("HudFrame")).Y>=c.UI<Border>("HudShot").ActualHeight,"photo navigation sits outside the screenshot");
            Check(c.UI<TextBlock>("PhotoCount").Text=="2 / 4","photo arrows update image and visible counter");
            Check(((ImageBrush)c.UI<Border>("HudShot").Background).Stretch==Stretch.Uniform,"gallery preview does not crop screenshots into similar-looking strips");
            var full=new GalleryViewer(c.Window,new[]{Path.Combine(root,@"setup\app\assets\hud_after.png"),Path.Combine(root,@"setup\app\assets\hud_photo_2.png")},0,"Compact",false,true);
            full.Show();Wait(()=>full.Picture.Source!=null);full.Step(1);
            var secondPhoto=WindowController.Bitmap(Path.Combine(root,@"setup\app\assets\hud_photo_2.png"));
            Wait(()=>full.Index==1&&Object.ReferenceEquals(full.Picture.Source,secondPhoto));
            Check(full.Counter.Text=="2 / 2"&&full.Picture.Stretch==Stretch.Uniform,"large viewer browses full uncropped screenshots");full.Close();
            Check(c.Selection().Customization.Resources=="corner","corner placement default remains an explicit setting");
            Check(c.Selection().ClickThrough,"transparent HUD input defaults to the installed behaviour");
            c.UI<CheckBox>("ClickThroughSwitch").IsChecked=false;
            Check(!c.Selection().ClickThrough,"HUD input switch can restore blocking");
            c.UI<CheckBox>("ClickThroughSwitch").IsChecked=true;
            var dialog=new CustomizationDialog(c.Window,c.Selection().Customization,"tactical",false,Path.Combine(root,@"setup\app\assets"));
            Check(dialog.CardsChoice.Style==c.Window.FindResource("TahoeCombo"),"settings use the shared Tahoe control system");
            Check(Enumerable.Range(-12,25).All(n=>!CustomizationDialog.HueLabel("compact",n*15,false).Any(Char.IsDigit)),"hue is shown as a colour name instead of degrees");
            dialog.Show();Pump(60);Render(dialog,Path.Combine(root,@"build\native-customization.png"));
            dialog.ResourcesChoice.SelectedIndex=1;dialog.CardsChoice.SelectedIndex=0;dialog.BackgroundChoice.SelectedIndex=2;dialog.HueSlider.Value=90;
            Check(dialog.Value.Resources=="center"&&dialog.Value.Cards==65&&dialog.Value.Background==100&&dialog.Value.Hue==90,"settings controls update live customization independently");
            dialog.WhiteChoice.IsChecked=true;Pump(60);Check(dialog.Value.White&&CustomizationDialog.ColourLabel("tactical",dialog.Value,false)=="Белый"&&CustomizationDialog.ColourLabel("tactical",dialog.Value,true)=="White","white HUD choice is stored and named");
            Render(dialog,Path.Combine(root,@"build\native-customization-white.png"));
            dialog.HueSlider.Value=0;Check(!dialog.Value.White&&dialog.WhiteChoice.IsChecked!=true,"moving the hue slider replaces white");
            dialog.ResourcesChoice.SelectedIndex=0;Check(dialog.Value.Resources=="corner","resources can be switched back to the corner");dialog.Close();
            {var td=new CustomizationDialog(c.Window,new HudCustomization(),"compact",false);td.Show();Pump(60);
             Check(td.TabsChoice.IsVisible&&td.TabsChoice.IsChecked==true,"Starkoff settings offer the category tabs switch, on by default");
             td.TabsChoice.IsChecked=false;Pump(30);Check(!td.Value.Tabs&&td.Value.Key=="corner-80-0-1-notabs","switching the tabs off picks the layout without tabs");
             Render(td,Path.Combine(root,@"build\native-starkoff-notabs.png"));td.Close();
             var tt=new CustomizationDialog(c.Window,new HudCustomization(),"tactical",false);tt.Show();Pump(30);Check(!tt.TabsChoice.IsVisible&&tt.Value.Tabs,"other HUDs keep their tabs");tt.Close();}
            {var sd=new CustomizationDialog(c.Window,new HudCustomization{Background=100},"compact",false,Path.Combine(root,@"setup\app\assets"));sd.Show();Pump(60);Render(sd,Path.Combine(root,@"build\native-starkoff.png"));sd.Close();}
            {var c1=new HudCustomization{Resources="corner",Cards=65,Background=100,Hue=90,Indicators=false}.For("compact");var c2=new HudCustomization{Resources="center",Background=100}.For("compact");Check(c1.Cards==80&&c1.Hue==0&&c1.Indicators&&c1.Background==0&&c2.Background==0,"Starkoff only varies resource position");}
            Render(c.Window,Path.Combine(root,@"build\native-compact.png"));
            c.UI<RadioButton>("NavAbout").IsChecked=true;Pump(300);
            Check(c.UI<ScrollViewer>("AboutPage").Visibility==Visibility.Visible&&c.UI<Button>("InstallBtn").Visibility==Visibility.Collapsed&&c.UI<Button>("MatchroomDownload")!=null,"About page shows the developer and Matchroom download without the install button");
            Check(c.UI<Image>("AuthorAvatar").Stretch==Stretch.Uniform&&c.UI<Image>("AuthorAvatar").ActualHeight>=270,"author portrait displays the full original artwork including the collar and medal");
            Render(c.Window,Path.Combine(root,@"build\native-about.png"));
            {var pick=Matchroom.Pick("{\"tag_name\":\"v1.2.3\",\"assets\":[{\"name\":\"Matchroom.Next.v1.2.3.exe\",\"browser_download_url\":\"https://github.com/DaniilMokhnatkin/MatchroomNext/releases/download/v1.2.3/Matchroom.Next.v1.2.3.exe\"},{\"name\":\"x.sha256.txt\",\"browser_download_url\":\"https://github.com/DaniilMokhnatkin/MatchroomNext/releases/download/v1.2.3/x.sha256.txt\"},{\"name\":\"evil.exe\",\"browser_download_url\":\"https://evil.example/evil.exe\"}]}");
             {var kadr=Matchroom.Pick("{\"tag_name\":\"v1.0.15\",\"assets\":[{\"name\":\"Kadr-Setup.exe\",\"browser_download_url\":\"https://github.com/DaniilMokhnatkin/Kadr/releases/download/v1.0.15/Kadr-Setup.exe\"},{\"name\":\"SHA256SUMS.txt\",\"browser_download_url\":\"https://github.com/DaniilMokhnatkin/Kadr/releases/download/v1.0.15/SHA256SUMS.txt\"}]}",Matchroom.KadrRepo);Check(kadr.Name=="Kadr-Setup.exe"&&kadr.HashUrl!=null,"Kadr download picks its installer and SHA256SUMS");}
             Check(pick.Name=="Matchroom.Next.v1.2.3.exe"&&pick.HashUrl!=null&&pick.Url.StartsWith("https://github.com/DaniilMokhnatkin/MatchroomNext/releases/download/"),"Matchroom download picks the installer and its checksum from the official repository only");
             Check(Matchroom.ExpectedHash("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  file.exe")!=null&&Matchroom.ExpectedHash("nonsense")==null,"checksum file is parsed strictly");}
            {string rel="https://github.com/DaniilMokhnatkin/forts-compact-hud/releases/download/v1.7.1/";var own=Matchroom.Pick("{\"tag_name\":\"v1.7.1\",\"assets\":[{\"name\":\"Forts-Setup.zip\",\"browser_download_url\":\""+rel+"Forts-Setup.zip\"},{\"name\":\"Forts.Setup.exe\",\"browser_download_url\":\""+rel+"Forts.Setup.exe\"},{\"name\":\"SHA256SUMS.txt\",\"browser_download_url\":\""+rel+"SHA256SUMS.txt\"}]}","DaniilMokhnatkin/forts-compact-hud");Check(own.Name=="Forts.Setup.exe"&&own.HashUrl!=null,"in-app update picks the installer exe and checksum, not the zip");}
            c.UI<RadioButton>("NavCross").IsChecked=true;Pump(400);c.UI<Slider>("SizeSlider").Value=75;
            Check(c.UI<TextBlock>("SizeValue").Text=="75%","native slider updates preview");
            c.Window.UpdateLayout();var picker=c.UI<Panel>("Tiles");
            int columnCount=c.UI<System.Windows.Controls.Primitives.UniformGrid>("Tiles").Columns;
            var first=(RadioButton)picker.Children[0];var sixth=(RadioButton)picker.Children[columnCount-1];
            var firstWell=(Border)first.Template.FindName("Well",first);var sixthWell=(Border)sixth.Template.FindName("Well",sixth);
            double leftGap=firstWell.TranslatePoint(new Point(),picker).X;
            double rightGap=picker.ActualWidth-sixthWell.TranslatePoint(new Point(sixthWell.ActualWidth,0),picker).X;
            Check(Math.Abs(leftGap-rightGap)<1&&rightGap<12,"crosshair columns fill the panel with balanced side gaps");
            var newTiles=c.UI<Panel>("Tiles").Children.OfType<RadioButton>().Where(t=>System.Windows.Automation.AutomationProperties.GetAutomationId(t).StartsWith("Crosshair-duo_")||System.Windows.Automation.AutomationProperties.GetAutomationId(t).StartsWith("Crosshair-neo_")).ToArray();
            Check(newTiles.Length==32,"all 32 Duo / Neo crosshairs appear in the picker");
            foreach(var tile in newTiles){
                tile.IsChecked=true;var selected=c.Selection();
                Check(selected.Color=="white"&&selected.Size==75&&!c.UI<Grid>("ColourControls").IsEnabled&&Object.ReferenceEquals(c.UI<Image>("AfterImage").Source,WindowController.Bitmap(Path.Combine(root,@"setup\app\assets\crosshair_"+selected.Crosshair+"_75.png"))),selected.Crosshair+" shows the actual multicolour size preview");
            }
            foreach(int size in new[]{50,100,150,200}){c.UI<Slider>("SizeSlider").Value=size;Check(c.Selection().Size==size,"accent cursor supports "+size+"% in the UI");}
            newTiles.First(t=>System.Windows.Automation.AutomationProperties.GetAutomationId(t)=="Crosshair-neo_prism").IsChecked=true;
            c.UI<Slider>("SizeSlider").Value=150;c.Window.UpdateLayout();newTiles[16].BringIntoView();Pump(400);Render(c.Window,Path.Combine(root,@"build\native-crosshair-packs.png"));
            c.UI<Panel>("Tiles").Children.OfType<RadioButton>().First(t=>System.Windows.Automation.AutomationProperties.GetAutomationId(t)=="Crosshair-cross").IsChecked=true;
            Check(c.UI<Grid>("ColourControls").IsEnabled,"classic cursor still enables colour selection after an accent cursor");
            c.UI<CheckBox>("CrossSwitch").IsChecked=false;
            c.UI<CheckBox>("CrossSwitch").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(!c.UI<Grid>("SizeControls").IsEnabled,"crosshair toggle disables size control");
            c.UI<CheckBox>("CrossSwitch").IsChecked=true;c.SelectLayout("zors");
            var brush=(SolidColorBrush)c.Window.Resources["Accent"];
            Check(brush.HasAnimatedProperties&&!brush.IsFrozen,"theme uses native WPF animation clocks");
            Pump(160);Color before=brush.Color;c.SelectLayout("compact");var reverse=(SolidColorBrush)c.Window.Resources["Accent"];
            Check(Math.Abs(reverse.Color.R-before.R)<25,"interrupted transition starts from current colour");
            Pump(600);
            Check(Object.ReferenceEquals(reverse,c.Window.Resources["Accent"]),"theme does not replace resources every frame");
            Check(reverse.Color.A==255&&reverse.Color==Color.FromRgb(146,200,255)||reverse.Color==Color.FromRgb(23,97,199),"reverse transition ends at neutral colour");
            c.SelectLayout("zors");c.UI<RadioButton>("NavHud").IsChecked=true;Pump(650);Render(c.Window,Path.Combine(root,@"build\native-zors.png"));
            Check(c.UI<TextBlock>("LayoutTitle").Text.Contains("Zors"),"Zors content updates");
            c.SelectLayout("tactical");Pump(100);
            Check(c.UI<TextBlock>("LayoutTitle").Text.Contains("RobberFox")&&c.UI<Button>("LayoutLink").Content.ToString().Contains("RobberFox"),"Tactical credits RobberFox in the UI");
            Wait(()=>c.UI<TextBlock>("PhotoCount").Text=="1 / 2");Check(c.UI<TextBlock>("ShotCaption").Text.Contains("центру"),"Tactical gallery uses both real gameplay screenshots");
            c.SelectLayout("minimalist");Check(c.UI<Button>("CustomizationBtn").Visibility==Visibility.Collapsed&&c.Selection().Customization==null,"Minimalist cannot inherit customization");
            c.SelectLayout("zors");
            Check(c.UI<Button>("CustomizationBtn").Visibility==Visibility.Visible&&c.Selection().Customization!=null,"Zors offers resource placement settings");
            app.Dispatcher.BeginInvoke(new Action(()=>{
                var zd=SheetView.OpenSheets(c.Window).OfType<CustomizationDialog>().Single();
                Check(zd.Title.Contains("Zors.o")&&zd.CardsChoice.Visibility==Visibility.Collapsed&&zd.BackgroundChoice.Visibility==Visibility.Collapsed,"Zors settings identify the theme and only expose resource placement");
                zd.ResourcesChoice.SelectedIndex=0;Render(zd,Path.Combine(root,@"build\native-zors-corner.png"));
                Check(zd.Value.Resources=="corner"&&zd.Value.Cards==80&&zd.Value.Hue==0&&!zd.Value.White,"Zors corner choice preserves the original styling");
                zd.ResourcesChoice.SelectedIndex=1;Render(zd,Path.Combine(root,@"build\native-zors-center.png"));zd.DialogResult=true;
            }));
            c.UI<Button>("CustomizationBtn").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(c.Selection().Customization.Resources=="center","Zors settings button applies the selected resource position");
            Check(!c.UI<Button>("CustomizationBtn").ToolTip.ToString().Contains("80%"),"Zors settings tooltip describes only the available resource option");
            c.SelectLayout("grib");Pump(600);
            Check(c.Theme.Current=="grib"&&c.Selection().Crosshair=="grib"&&c.Selection().Color=="white"&&!c.UI<Grid>("ColourControls").IsEnabled,"Grib selects its full-colour mushroom cursor and installer theme");
            Check(c.UI<TextBlock>("LayoutTitle").Text=="♂ True Grib Version ♂"&&c.UI<Button>("LayoutLink").Visibility==Visibility.Collapsed,"Grib has its own title and no unrelated author link");
            Wait(()=>c.UI<TextBlock>("ShotCaption").Text=="В игре");
            Check(c.UI<TextBlock>("PhotoCount").Text=="1 / 1"&&Directory.GetFiles(Path.Combine(root,@"setup\app\assets\gallery\grib")).Length==1,"Grib gallery contains only the user's gameplay screenshot");
            Render(c.Window,Path.Combine(root,@"build\native-grib.png"));
            var gd=new CustomizationDialog(c.Window,c.Selection().Customization,"grib",false,Path.Combine(root,@"setup\app\assets"));gd.Show();gd.ResourcesChoice.SelectedIndex=0;Pump(30);Render(gd,Path.Combine(root,@"build\native-grib-corner.png"));
            Check(gd.Title.Contains("♂ True Grib Version ♂")&&gd.Value.Resources=="corner"&&gd.CardsChoice.Visibility==Visibility.Collapsed,"Grib settings expose resource placement with the correct theme title");gd.ResourcesChoice.SelectedIndex=1;Check(gd.Value.Resources=="center","Grib resources can move to the centre");gd.Close();
            c.UI<RadioButton>("NavCross").IsChecked=true;Pump(30);Render(c.Window,Path.Combine(root,@"build\native-grib-cursor.png"));
            c.UI<CheckBox>("CrossSwitch").IsChecked=false;Check(c.Selection().Crosshair==null,"Grib cursor can be disabled independently");c.UI<CheckBox>("CrossSwitch").IsChecked=true;
            c.UI<RadioButton>("NavIcons").IsChecked=true;
            var iconSliders=c.UI<StackPanel>("IconRows").Children.OfType<Grid>().SelectMany(row=>row.Children.OfType<Slider>()).ToDictionary(System.Windows.Automation.AutomationProperties.GetAutomationId);
            var sizes=iconSliders.Where(p=>p.Key.StartsWith("IconSize-",StringComparison.Ordinal)).ToArray();
            Check(sizes.Select(p=>p.Key).SequenceEqual(new[]{"IconSize-extinguisher","IconSize-under_construction","IconSize-repair","IconSize-scrap"})
                &&sizes.All(p=>p.Value.Minimum==10&&p.Value.Maximum==100&&p.Value.Value==100),"all four icons have a 10–100 percent size slider");
            var scrapSlider=iconSliders["Opacity-scrap"];var scrapSize=iconSliders["IconSize-scrap"];
            scrapSlider.Value=25;scrapSize.Value=55;
            iconSliders["IconSize-extinguisher"].Value=10;
            iconSliders["IconSize-under_construction"].Value=75;
            iconSliders["IconSize-repair"].Value=40;
            iconSliders["Opacity-repair"].Value=60;
            var preview=c.UI<StackPanel>("IconPreview").Children.OfType<Image>().Last();
            var selection=c.Selection();
            Check(selection.Icons["scrap"]==25&&selection.IconSizes["scrap"]==55&&selection.IconSizes["extinguisher"]==10&&selection.IconSizes["under_construction"]==75
                &&preview.Opacity==0.25&&((ScaleTransform)preview.RenderTransform).ScaleX==0.55&&preview.RenderTransformOrigin==new Point(0.5,0.5),
                "icon preview combines independent opacity and centered size");
            var repairPreview=c.UI<StackPanel>("IconPreview").Children.OfType<Image>().ElementAt(2);
            Check(selection.IconSizes["repair"]==40&&selection.Icons["repair"]==60
                &&repairPreview.Opacity==0.6&&((ScaleTransform)repairPreview.RenderTransform).ScaleX==0.4,
                "repair size and opacity preview correctly together");
            c.UI<CheckBox>("ReloadTimerSwitch").IsChecked=false;
            c.UI<Slider>("BuildTimerScale").Value=135;
            iconSliders["Opacity-under_construction"].Value=0;
            Check(c.Selection().Timers["reload_timer"]==0&&c.Selection().Timers["build_timer"]==135&&c.Selection().Icons["under_construction"]==0
                &&!c.UI<Slider>("ReloadTimerScale").IsEnabled,"timer switches, scale and construction icon are independent");
            Pump(650);Render(c.Window,Path.Combine(root,@"build\native-grib-icons.png"));
            c.UI<Button>("IconsReset").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(c.Selection().Timers.Values.All(v=>v==100)&&c.Selection().Icons.Values.All(v=>v==100)&&c.Selection().IconSizes.Values.All(v=>v==100),"icon reset restores both controls to 100 percent");
            c.UI<CheckBox>("HudSwitch").IsChecked=false;c.UI<CheckBox>("CrossSwitch").IsChecked=false;
            c.UI<CheckBox>("ReloadTimerSwitch").IsChecked=false;
            Check(c.UI<Button>("InstallBtn").Content.ToString()=="Далее"&&!c.UI<Button>("ReviewBtn").IsVisible,"icons are step four with Next only");
            c.UI<Button>("InstallBtn").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(300);
            Check(c.Page=="BackgroundPage"&&c.UI<Button>("InstallBtn").IsEnabled,"timers can be changed without selecting a HUD or background");
            // Fixture intentionally has no mouse_states.lua. Back must work on errors, too.
            ConfirmReview(c,Path.Combine(root,@"build\review-error.png"));
            Wait(()=>c.UI<Button>("DoneBtn").Visibility==Visibility.Visible);
            Check(c.UI<TextBlock>("WorkTitle").Text=="Не получилось"&&c.UI<Button>("BackBtn").IsVisible&&c.Window.FindName("PrevBtn")==null,"one Back button on failure");
            c.UI<Button>("BackBtn").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Wait(()=>c.Ready.IsCompleted);
            Check(c.Page=="BackgroundPage"&&c.Selection().Timers["reload_timer"]==0&&c.UI<Button>("InstallBtn").IsEnabled,"failed installation keeps the choices for correction");
            c.UI<CheckBox>("ReloadTimerSwitch").IsChecked=true;
            iconSliders["IconSize-repair"].Value=50;
            Check(c.UI<Button>("InstallBtn").IsEnabled,"repair size can be applied without installing a HUD or crosshair");
            iconSliders["IconSize-repair"].Value=100;c.UI<CheckBox>("HudSwitch").IsChecked=true;
            c.SelectLayout("zors");
            c.UI<RadioButton>("NavBackup").IsChecked=true;Pump(300);
            Check(c.UI<Button>("FeedbackBtn")!=null&&c.UI<Button>("CheckUpdateBtn")!=null,"feedback and manual update actions are present");
            Wait(()=>c.UI<Button>("CheckUpdateBtn").IsEnabled);
            c.UI<Button>("CheckUpdateBtn").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(c.UI<ProgressBar>("UpdateProgress").Visibility==Visibility.Visible&&!c.UI<Button>("CheckUpdateBtn").IsEnabled,"manual update check animates and prevents duplicate requests");
            Wait(()=>c.UI<Button>("CheckUpdateBtn").IsEnabled);var resultText=c.UI<TextBlock>("UpdateStatus").Text;
            bool retry=resultText=="Не удалось проверить. Повторите позже."&&c.UI<Button>("CheckUpdateBtn").IsVisible;
            Check((retry||resultText.StartsWith("Установлена актуальная версия")||c.UI<FrameworkElement>("UpdateLink").IsVisible)&&c.UI<ProgressBar>("UpdateProgress").Visibility==Visibility.Collapsed,"manual update check reports version, update or actionable failure: "+resultText);
            var feedback=new FeedbackDialog(c.Window,Path.Combine(game,"unconfigured-feedback"),"version=test; layout=zors",false);feedback.Show();Pump(80);
            feedback.Description.Text="Ошибка при установке";Check(!feedback.SendButton.IsEnabled,"unconfigured feedback cannot claim to send");Render(feedback,Path.Combine(root,@"build\native-feedback.png"));feedback.Close();
            if(FeedbackClient.Endpoint(Path.Combine(root,"setup"))!=null){
                var connected=new FeedbackDialog(c.Window,Path.Combine(root,"setup"),"version=test; layout=zors",false);connected.Show();connected.Description.Text="Проверка формы без отправки";Pump(40);
                Check(connected.SendButton.IsEnabled,"embedded public endpoint enables feedback after a description is entered");Render(connected,Path.Combine(root,@"build\native-feedback-connected.png"));connected.Close();
            }
            bool rejected=false;try{FeedbackClient.Mime(new byte[]{77,90,0,0,0,0,0,0});}catch(InvalidDataException){rejected=true;}Check(rejected,"feedback rejects disguised non-image attachments");
            using(var form=FeedbackClient.BuildBody("Русский текст","","version=test",new byte[]{137,80,78,71,13,10,26,10,0,0})){
                string raw=form.ReadAsStringAsync().GetAwaiter().GetResult();
                Check(raw.Contains("name=\"description\"")&&raw.Contains("name=\"contact\"")&&raw.Contains("name=\"details\"")&&raw.Contains("name=\"screenshot\"")&&raw.Contains("filename=\"screenshot.png\""),"feedback serializes quoted multipart names and filename for Cloudflare");
            }
            // ---- cursor page ----
            c.UI<RadioButton>("NavCursor").IsChecked=true;Pump(500);
            Check(c.Selection().Cursor==null&&c.Selection().CursorTextures==null&&c.CursorChoice=="keep","cursor page changes nothing by default");
            Check(c.UI<Panel>("CursorTiles").Children.Count>=CursorArt.Sets.Length+2,"every stock set, keep and own tiles are offered");
            Check(c.UI<TextBlock>("CursorNote").Text.Contains("Zors")&&c.UI<TextBlock>("CursorAfterLabel").Text.StartsWith("От HUD")&&c.UI<Image>("CursorAfter").Source!=null,"keeping the cursor under Zors says the HUD brings its own and shows it");
            Render(c.Window,Path.Combine(root,@"build\native-cursor-keep.png"));
            foreach(var set in CursorArt.Sets){
                c.SelectCursor(set.Id);var pick=c.Selection();
                Check(pick.Cursor==set.Id&&pick.CursorTextures.Count==3&&pick.CursorTextures.Values.All(t=>t.Length==128+64*64*4),set.Id+" renders pointer, link and camera textures");
            }
            c.SelectCursor("tahoe");var tahoe=c.Selection().CursorTextures["mouse_normal.dds"];
            c.UI<Slider>("CursorSizeSlider").Value=60;Check(c.Selection().CursorSize==60&&!c.Selection().CursorTextures["mouse_normal.dds"].SequenceEqual(tahoe),"cursor size changes the texture");
            c.UI<Slider>("CursorSizeSlider").Value=100;
            var swatch=c.UI<Panel>("CursorSwatches").Children.OfType<RadioButton>().Single(b=>(string)b.Tag=="green");swatch.IsChecked=true;
            Check(c.Selection().CursorColor=="green"&&!c.Selection().CursorTextures["mouse_normal.dds"].SequenceEqual(tahoe),"cursor colour changes the texture");
            Check(c.UI<Button>("InstallBtn").Content.ToString()=="Далее"&&c.UI<TextBlock>("Summary").Text.Contains("Курсор «"),"cursor choice appears in the summary");
            c.SelectCursor("mushroom");Pump(600);
            Check(c.UI<FrameworkElement>("CursorColourRow").Visibility==Visibility.Collapsed,"a set with fixed colours hides the swatches");
            c.SelectCursor("tahoe");Check(c.Selection().CursorColor=="green","a set with fixed colours does not replace the colour the player picked");
            c.SelectCursor("neon");Pump(700);Render(c.Window,Path.Combine(root,@"build\native-cursor-neon.png"));
            var pointerPng=Path.Combine(game,"own-pointer.png");
            {var visual=new DrawingVisual();using(var dc=visual.RenderOpen())dc.DrawGeometry(Brushes.Orange,new Pen(Brushes.Black,6),Geometry.Parse("M8,8 L8,180 L52,138 L84,208 L116,194 L84,126 L146,126 Z"));
             var bmp=new RenderTargetBitmap(220,220,96,96,PixelFormats.Pbgra32);bmp.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var s=File.Create(pointerPng))png.Save(s);}
            Check(c.SetCursorFile(CursorRole.Pointer,pointerPng),"an own PNG loads");
            var mine=c.Selection();
            Check(mine.Cursor=="custom"&&mine.CursorTextures.Count==1&&mine.CursorTextures.ContainsKey("mouse_normal.dds")&&mine.CursorSources.ContainsKey("mouse_normal.dds"),"own pointer replaces only the pointer");
            var composed=CursorArt.FromDds(mine.CursorTextures["mouse_normal.dds"]);var composedPx=new byte[64*64*4];composed.CopyPixels(composedPx,64*4,0);
            Check(Enumerable.Range(0,6).Any(x=>Enumerable.Range(0,6).Any(y=>composedPx[(y*64+x)*4+3]>128)),"own pointer tip lands on the game's click point");
            Pump(700);Render(c.Window,Path.Combine(root,@"build\native-cursor-own.png"));
            var bad=Path.Combine(game,"broken.cur");File.WriteAllBytes(bad,new byte[]{1,2,3,4,5,6,7,8});
            Check(!c.SetCursorFile(CursorRole.Link,bad)&&c.UI<TextBlock>("CursorStatus").Text.Length>0&&c.Selection().CursorTextures.Count==1,"a damaged file is reported and changes nothing");
            {var spot=new CursorHotspotDialog(c.Window,CursorArt.Load(pointerPng,CursorRole.Pointer),CursorRole.Pointer,false,100,WindowController.Bitmap(Path.Combine(root,@"setup\app\assets\scene.png")));
             spot.Show();Pump(700);var auto=spot.Hotspot;spot.SetHotspot(new Point(60,60));Pump(60);Check(spot.Hotspot==new Point(60,60)&&auto!=spot.Hotspot,"click point can be moved");
             spot.SetHotspot(new Point(219,219));Pump(60);Check(!spot.CanApply,"a click point that would leave an invisible cursor cannot be applied");
             spot.SetHotspot(new Point(60,60));Pump(60);Check(spot.CanApply,"a usable click point can be applied again");
             Render(c.Window,Path.Combine(root,@"build\native-cursor-hotspot.png"));spot.Close();Pump(500);}
            Check(!SheetView.OpenSheets(c.Window).Any()&&c.UI<Grid>("SheetLayer").Children.Count==0,"closed sheets leave nothing over the window");
            c.ClearCursorFile(CursorRole.Pointer);Check(c.Selection().Cursor==null,"removing the only own file leaves the game cursor");
            if(CursorArt.WindowsSchemeFiles().Count>0){
                c.SelectCursor("windows");var win=c.Selection();Check(win.Cursor=="windows"&&win.CursorTextures.Count>=1,"the current Windows cursors can be taken into the game");
                Pump(700);Render(c.Window,Path.Combine(root,@"build\native-cursor-windows.png"));
            }
            c.SelectCursor("keep");Pump(400);c.UI<Slider>("CursorSizeSlider").Value=100;
            if(!Motion.Reduced&&SystemParameters.ClientAreaAnimation){
                var files=c.UI<FrameworkElement>("CursorFiles");
                c.SelectCursor("custom");Pump(900);double open=files.ActualHeight;
                c.SelectCursor("keep");Pump(90);double closing=files.MaxHeight;
                c.SelectCursor("custom");double reversed=files.MaxHeight;
                Check(open>100&&closing<open&&!Double.IsInfinity(reversed)&&Math.Abs(reversed-closing)<2,"a section reversed while closing springs back from where it is");
                c.SelectCursor("keep");Pump(900);c.SelectCursor("custom");Pump(280);
                Check(files.MaxHeight>open*0.6,"a section opened again slides to its full height");
                c.SelectCursor("keep");Pump(900);
            }

            c.SelectCursor("tahoe");
            c.UI<RadioButton>("NavHud").IsChecked=true;Pump(400);
            var advance=c.UI<Button>("InstallBtn");
            Action press=()=>advance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            foreach(string page in new[]{"CrossPage","CursorPage","IconsPage","BackgroundPage"}){
                Check(advance.IsEnabled&&advance.Content.ToString()=="Далее"&&!c.UI<Button>("ReviewBtn").IsVisible,"only Next before "+page);
                press();press();Pump(400);
                Check(c.Page==page&&!SheetView.OpenSheets(c.Window).Any(),"one step per action even on duplicate input: "+page);
            }
            Check(advance.Content.ToString()=="Установить"&&c.UI<Button>("ReviewBtn").IsVisible&&c.UI<TextBlock>("StepCount").Text=="5 из 5","Install and optional review only at the end");
            c.UI<Button>("BackBtn").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(300);
            Check(c.Page=="IconsPage"&&c.Selection().Cursor=="tahoe"&&advance.Content.ToString()=="Далее","Back keeps the selected cursor and restores Next");
            iconSliders["IconSize-repair"].Value=65;
            // The HUD theme must reach controls inside grouped boxes, not only the bare ones.
            var intro=c.UI<CheckBox>("IntroSwitch");intro.ApplyTemplate();
            Check(((SolidColorBrush)((Border)intro.Template.FindName("On",intro)).Background).Color==((SolidColorBrush)c.Window.Resources["Accent"]).Color&&((SolidColorBrush)c.Window.Resources["Accent"]).Color!=Color.FromRgb(10,122,255),"switches inside grouped boxes take the HUD theme colour");
            press();Pump(500);
            Check(c.Page=="BackgroundPage"&&advance.IsEnabled,"a background is optional");
            c.SetBackground(false,background,"menu.png");c.SetBackground(true,background,"lobby.png");
            var all=c.Pending(c.Selection());
            Check(all.Where(i=>i.Enabled).Select(i=>i.Page).Distinct().Count()==5,"one plan contains all five steps");
            var art=all.Where(i=>i.Page=="BackgroundPage").ToList();art[0].Enabled=false;
            var partial=WindowController.Plan(all);
            Check(partial.MenuBackground==null&&partial.ScreensBackground!=null&&partial.Hud,"review can omit only the menu art");
            Render(c.Window,Path.Combine(root,@"build\wizard-final.png"));
            press();
            Check(c.Page=="WorkPage"&&!SheetView.OpenSheets(c.Window).Any(),"Install applies all five steps directly");
            Wait(()=>c.UI<Button>("DoneBtn").Visibility==Visibility.Visible);
            Pump(550);Render(c.Window,Path.Combine(root,@"build\studio-result.png"));
            Check(!SheetView.OpenSheets(c.Window).Any()&&c.UI<TextBlock>("WorkText").Text.Contains("Скин HUD")&&c.UI<Button>("LaunchBtn").IsVisible,"a single result page includes the skin reminder");
            Check(c.UI<TextBlock>("WorkText").Text.Contains("Скин меню")&&HudSkinWarningDialog.Message(true,true,null,true).Contains("Menu Skin"),"Zors warning requires both Default HUD skin and Default menu background");
            Check(c.UI<TextBlock>("WorkTitle").Text=="Готово","native UI completes installation");
            var result=engine.Status(game);
            Check(result.Layout=="zors"&&result.Crosshair=="zors"&&result.Cursor=="tahoe"&&result.IconSizes["repair"]==65&&result.MenuBackground&&result.ScreensBackground,"combined install writes every component");
            Check(File.ReadAllBytes(Path.Combine(game,@"data\ui\textures\menu_backgrounds\base\FE-MainMenu-BG.dds")).SequenceEqual(BackgroundTexture.Prepare(background)),"explicit menu image wins over bundled Zors art");
            Check(c.UI<Button>("BackBtn").IsVisible&&!c.UI<Button>("InstallBtn").IsDefault,"one Back button after installing HUD, no hidden default Install");
            c.UI<Button>("BackBtn").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Wait(()=>c.Ready.IsCompleted);
            Check(c.Page=="BackgroundPage"&&c.UI<StackPanel>("Nav").IsEnabled&&c.UI<Button>("ChangeFolder").IsEnabled&&!c.UI<Button>("DoneBtn").IsVisible,"Back after HUD installation restores the installer");
            c.UI<Button>("BackBtn").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(c.Page=="IconsPage","Back follows actual tab history after installation");
            c.UI<CheckBox>("BuildTimerSwitch").IsChecked=false;
            var isolated=WindowController.Plan(c.Pending(c.Selection()));
            Check(isolated.Timers.Count==1&&!isolated.Hud&&isolated.Cursor==null&&isolated.Crosshair==null&&isolated.MenuBackground==null&&isolated.ScreensBackground==null,"editing a timer after returning does not reinstall the previous selection");
            var withCursor=engine.Status(game);
            Check(withCursor.Cursor=="tahoe"&&withCursor.CursorInstalled&&Engine.Hash(Path.Combine(game,@"data\ui\textures\mouse_normal.dds"))!=Engine.Hash(Path.Combine(root,@"setup\payload\layouts\zors\textures\mouse_normal.dds")),"the chosen cursor installs over the Zors cursor");
            c.Window.Close();
            var reduced=new WindowController(Path.Combine(root,"setup"),game,"en",true);reduced.Window.Show();Wait(()=>reduced.Ready!=null&&reduced.Ready.IsCompleted);reduced.SelectLayout("zors");
            Check(!((SolidColorBrush)reduced.Window.Resources["Accent"]).HasAnimatedProperties,"reduced motion applies theme immediately");
            Check(reduced.UI<Button>("InstallBtn").Content.ToString()=="Next","English UI translated");
            // The translation table is case-insensitive: a lower-case twin would silently rename a title.
            var cursorNav=(StackPanel)reduced.UI<RadioButton>("NavCursor").Content;
            Check(cursorNav.Children.OfType<TextBlock>().Any(t=>t.Text=="Cursor")&&reduced.UI<Panel>("CursorTiles").Children.OfType<RadioButton>().Any(t=>(string)t.Content=="Glass"),"English cursor page and its sets are translated");
            reduced.SelectCursor("keep");
            Check(reduced.UI<TextBlock>("CursorAfterLabel").Text=="Already in the game"&&reduced.UI<TextBlock>("CursorNote").Text=="The cursor already in the game stays","keep shows the custom cursor that is already in the game");
            var back=reduced.UI<CheckBox>("RestoreCursorSwitch");back.IsChecked=true;back.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            var carried=new WindowController(Path.Combine(root,"setup"),game,"ru",true,reduced.Selection());carried.Window.Show();Wait(()=>carried.Ready!=null&&carried.Ready.IsCompleted);Pump(60);
            Check(carried.UI<CheckBox>("RestoreCursorSwitch").IsChecked==true&&carried.Selection().Cursor=="original","a pending return of the game cursor survives a language switch");
            carried.Window.Close();back.IsChecked=false;
            reduced.SelectLayout("grib");Check(reduced.UI<TextBlock>("HudTitle").Text.Contains("♂ True Grib Version ♂")&&reduced.UI<TextBlock>("LayoutText").Text.Contains("Skill not included")&&reduced.UI<TextBlock>("AfterLabel").Text.Contains("Mushroom"),"English Grib UI keeps the requested title and translates theme/cursor copy");
            Check(Engine.RequiresDefaultHudSkin("grib")&&Engine.RequiresDefaultHudSkin("zors")&&Engine.RequiresDefaultHudSkin("minimalist")&&Engine.RequiresDefaultHudSkin("tactical")&&!Engine.RequiresDefaultHudSkin("compact"),"default-skin requirement follows the installed HUD's supported skins");
            Check(HudSkinWarningDialog.Message(true).Contains("HUD Skin")&&HudSkinWarningDialog.Message(true).Contains("Default"),"default-skin warning has English instructions");
            Check(HudSkinWarningDialog.Message(false,false,"Firebird").Contains("Firebird")&&HudSkinWarningDialog.Message(false,false,"Firebird").Contains("совпадать"),"Starkoff warning names the selected skin and requires matching the game");
            {var warning=new HudSkinWarningDialog(reduced.Window,false,false,"Firebird");warning.Show();Pump(30);Render(warning,Path.Combine(root,@"build\native-starkoff-skin-warning.png"));warning.Close();}reduced.Window.Close();
            {var news=new WindowController(Path.Combine(root,"setup"),game,"ru",true);news.Window.Show();Wait(()=>news.Ready!=null&&news.Ready.IsCompleted);Wait(()=>news.UI<Button>("CheckUpdateBtn").IsEnabled);
             var toast=news.UI<FrameworkElement>("UpdateToast");Check(toast.Visibility!=Visibility.Visible,"no update card while the installer is current");
             news.ShowUpdate(new Version(9,9,0));Pump(200);
             var spot=toast.TranslatePoint(new Point(toast.ActualWidth,toast.ActualHeight),news.Window);
             Check(toast.Visibility==Visibility.Visible&&news.UI<TextBlock>("ToastTitle").Text=="Доступна версия 9.9.0"&&spot.X>news.Window.ActualWidth-40&&spot.Y<=news.Window.ActualHeight-60,"a new release slides a card in at the bottom right, above the action bar");
             Check(news.UI<FrameworkElement>("UpdateDot").Visibility==Visibility.Visible,"the Game section keeps its own update line");
             Render(news.Window,Path.Combine(root,@"build\native-update-toast.png"));
             news.ShowPage("WorkPage");Check(toast.Visibility!=Visibility.Visible,"the update card stays away during installation");
             news.ShowPage("HudPage");Check(toast.Visibility==Visibility.Visible,"the update card returns afterwards");
             news.UI<Button>("ToastLater").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));news.ShowUpdate(new Version(9,9,0));
             Check(toast.Visibility!=Visibility.Visible&&news.UI<FrameworkElement>("UpdateDot").Visibility==Visibility.Visible,"\"Later\" hides the card until the next start and keeps the dot");
             news.Window.Close();}
            var updater=new WindowController(Path.Combine(root,"setup"),game,"ru",true);updater.Window.Show();Wait(()=>updater.Ready!=null&&updater.Ready.IsCompleted);bool revealed=false;
            updater.CompleteSelfUpdate("Forts.Setup-1.8.4.exe",file=>{Check(updater.Window.IsVisible&&file=="Forts.Setup-1.8.4.exe","update helper starts before the old installer closes");revealed=true;});
            Check(revealed&&!updater.Window.IsVisible,"old installer closes after a successful update download");
            string updateDir=Path.Combine(game,"update-test");Directory.CreateDirectory(updateDir);
            string target=Path.Combine(updateDir,"Forts Setup.exe"),source=Path.Combine(updateDir,"download.exe");
            File.WriteAllText(target,"old");File.WriteAllText(source,"new");bool started=false;
            SelfUpdate.Apply(source,target,path=>{Check(path==target&&File.ReadAllText(path)=="new","new installer replaces the current file before launch");started=true;});
            Check(started&&File.ReadAllText(target)=="new"&&!File.Exists(source),"successful update restarts the replacement and removes its download");
            File.WriteAllText(source,"next");bool failed=false;try{SelfUpdate.Apply(source,target,path=>{throw new IOException("simulated launch failure");});}catch(IOException){failed=true;}
            Check(failed&&File.ReadAllText(target)=="new"&&File.ReadAllText(source)=="next","failed restart restores the old executable and keeps the download");
            engine.Restore(game,null);Console.WriteLine(checks+" UI CHECKS PASSED");return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{if(c!=null)c.Window.Close();app.Shutdown();if(game.StartsWith(Path.Combine(root,"build")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))Directory.Delete(game,true);}
    }
}
