using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Text;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Web.Script.Serialization;

namespace FortsSetup {
    public sealed class ThemeAnimator {
        readonly Window window;
        readonly Border tint,card;
        readonly Image art;
        readonly bool noMotion;
        public string Current {get;private set;}
        // Resources first (accent, grouped boxes, hairlines), then the two layers. Surfaces stay neutral:
        // a HUD theme changes the accent and barely tints the rest.
        static readonly string[] Keys={"Accent","Group","Separator","Tint","Card"};
        readonly bool light;
        public ThemeAnimator(Window w,Border t,Border c,Image a,bool reduced,bool pale=false) {window=w;tint=t;card=c;art=a;noMotion=reduced;Current="";light=pale;}
        public void Apply(string layout) {
            string name=layout=="compact"?"default":layout;if(Current==name)return;Current=name;
            int idx=Math.Max(0,Array.IndexOf(Engine.LayoutIds,layout));
            string accent=(light?new[]{"#1761C7","#7542B8","#087459","#915412","#B22C49"}:new[]{"#92C8FF","#CAB2FF","#99E4CA","#F3CB93","#FF9DB1"})[idx];
            string surface=(light?new[]{"#F3F6FB","#F5F2FA","#EFF7F4","#F9F6F1","#FCF3F4"}:new[]{"#18191E","#1A181F","#161D1C","#1E1C19","#1F191B"})[idx];
            var colors=new[]{accent,(light?"#10":"#0E")+accent.Substring(1),light?"#19000000":"#18FFFFFF",surface,"#00000000"};
            for(int i=0;i<Keys.Length;i++) {
                var old=i<3?(SolidColorBrush)window.Resources[Keys[i]]:(SolidColorBrush)(i==3?tint.Background:card.Background);
                Color from=old.Color,to=(Color)ColorConverter.ConvertFromString(colors[i]);
                var brush=new SolidColorBrush(noMotion?to:from);
                if(!noMotion) {
                    var anim=new ColorAnimation(from,to,TimeSpan.FromMilliseconds(420)) {EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut}};
                    // Attach the clock before assigning: template optimization cannot freeze an animated brush.
                    brush.BeginAnimation(SolidColorBrush.ColorProperty,anim,HandoffBehavior.SnapshotAndReplace);
                }
                if(i<3)window.Resources[Keys[i]]=brush;else if(i==3)tint.Background=brush;else card.Background=brush;
            }
        }
    }

    public sealed partial class WindowController {
        // .NET Framework without a targetFramework attribute still defaults to TLS 1.0; GitHub and Cloudflare require TLS 1.2.
        static WindowController(){System.Net.ServicePointManager.SecurityProtocol|=(System.Net.SecurityProtocolType)3072;}
        public readonly Window Window;
        public readonly ThemeAnimator Theme;
        public Task Ready {get;private set;}
        public string Layout {get;private set;}
        public string Page {get;private set;}
        public PackStatus Installed {get;private set;}
        readonly Engine engine;
        readonly Preferences preferences;
        bool replacingWindow;
        public string PreferredPage {get;set;}
        readonly string assets,lang;
        string game,skin="dlc3",cross="cross",color="white",updateRepo,lastPage="HudPage";
        readonly bool noMotion;
        bool initializing=true,busy,statusReady;
        bool checkingUpdates,downloadingUpdate,updateDismissed,toastShown;
        Version newVersion;
        HudCustomization customization=new HudCustomization();
        bool customizationChosen;
        int refreshVersion,galleryVersion;
        readonly Dictionary<string,string> english;
        readonly Dictionary<string,RadioButton> layouts=new Dictionary<string,RadioButton>(),skins=new Dictionary<string,RadioButton>(),tiles=new Dictionary<string,RadioButton>(),swatches=new Dictionary<string,RadioButton>();
        readonly Dictionary<string,Slider> iconSliders=new Dictionary<string,Slider>(),iconSizeSliders=new Dictionary<string,Slider>();
        readonly Dictionary<string,Image> iconImages=new Dictionary<string,Image>(),iconPreviews=new Dictionary<string,Image>();
        string iconArtLayout;
        static readonly ConcurrentDictionary<string,BitmapSource> Bitmaps=new ConcurrentDictionary<string,BitmapSource>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,string> layoutNames=new Dictionary<string,string>{{"compact","Starkoff"},{"zors","Zors.o"},{"minimalist","Minimalist"},{"tactical","Тактический"},{"grib","♂ True Grib Version ♂"}};
        readonly Dictionary<string,string> crossNames=new Dictionary<string,string>{
            {"cross","Крест"},{"gap_cross","Разрыв"},{"fine_cross","Тонкий"},{"bold_cross","Жирный"},{"dot","Точка"},{"dot_ring","Кольцо"},{"double_ring","Два кольца"},{"brackets","Рамка"},{"square","Квадрат"},{"diamond","Ромб"},{"chevron","Шеврон"},{"chevron_double","Шевроны"},{"x_cross","Икс"},{"t_cross","Т-образный"},{"scope","Оптика"},{"sniper","Снайпер"},{"mildot","Мил-дот"},{"arcade","Аркада"},{"zors","Zors.o"},{"grib","Гриб"},
            {"duo_cross","Duo Крест"},{"duo_horseshoe","Подкова"},{"duo_wings","Крылья"},{"duo_focus","Фокус"},
            {"duo_tripod","Тренога"},{"duo_diamond","Грани"},{"duo_bowl","Чаша"},{"duo_diagonal","Диагональ"},
            {"duo_parentheses","Скобки"},{"duo_aperture","Апертура"},{"duo_chevron","Остриё"},{"duo_notch","Выемка"},
            {"duo_hex","Соты"},{"duo_pointers","Указатели"},{"duo_range","Дальномер"},{"duo_optic","Три луча"},
            {"neo_prism","Призма"},{"neo_fang","Клык"},{"neo_halo","Ореол"},{"neo_fork","Камертон"},
            {"neo_triad","Триада"},{"neo_needle","Игла"},{"neo_eclipse","Затмение"},{"neo_kite","Кайт"},
            {"neo_anchor","Якорь"},{"neo_beacon","Маяк"},{"neo_orbit","Орбита"},{"neo_horizon","Горизонт"},
            {"neo_petal","Лепесток"},{"neo_pulse","Импульс"},{"neo_gate","Врата"},{"neo_star","Звезда"}};
        readonly Dictionary<string,string> skinNames=new Dictionary<string,string>{{"dlc3","Firebird"},{"base","По умолчанию"},{"dlc1","High Seas"},{"dlc2","Луноход"},{"pro","PRO"},{"elite","Elite"}};
        readonly Dictionary<string,string> iconNames=new Dictionary<string,string>{{"extinguisher","Тушение"},{"under_construction","Строительство"},{"repair","Ремонт"},{"scrap","Демонтаж"}};
        readonly Dictionary<string,string> colorNames=new Dictionary<string,string>{{"white","Белый"},{"green","Зелёный"},{"yellow","Жёлтый"},{"red","Красный"},{"cyan","Бирюзовый"}};
        string[] gallery=new string[0];int shotIndex;
        public T UI<T>(string name) where T:class {return (T)Window.FindName(name);}
        string L(string text) {string value;return lang=="en"&&english.TryGetValue(text,out value)?value:text;}
        void Text(string name,string value) {var block=UI<TextBlock>(name);block.Text=Bulleted(block,value);}
        // A "Bullet" line draws its bullet in a column of its own (hanging indent); a dash never starts a line.
        static string Bulleted(TextBlock block,string value) {
            if(value==null||!"Bullet".Equals(block.Tag))return value;
            if(value.StartsWith("• "))value=value.Substring(2);
            return value.Replace(" —","\u00A0—");
        }
        void Visible(string name,bool value) {UI<UIElement>(name).Visibility=value?Visibility.Visible:Visibility.Collapsed;}
        bool On(string name) {return UI<ToggleButton>(name).IsChecked==true;}
        public static BitmapSource Bitmap(string path) {return Bitmaps.GetOrAdd(path,p=>{var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.UriSource=new Uri(p);b.EndInit();b.Freeze();return b;});}
        BitmapSource Image(string name) {return Bitmap(Path.Combine(assets,name));}
        void Animate(DependencyObject target,DependencyProperty property,double to,int ms) {
            var animation=new DoubleAnimation(to,TimeSpan.FromMilliseconds(noMotion?0:ms)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
            var element=target as UIElement;if(element!=null)element.BeginAnimation(property,animation,HandoffBehavior.SnapshotAndReplace);
            else ((Animatable)target).BeginAnimation(property,animation,HandoffBehavior.SnapshotAndReplace);
        }
        RadioButton Choice(Panel parent,string style,string title,string group,string id,Action select) {
            var b=new RadioButton {Style=(Style)Window.FindResource(style),Content=title,GroupName=group,Tag=id};
            AutomationProperties.SetName(b,group+": "+title);AutomationProperties.SetAutomationId(b,group+"-"+id);
            b.Checked+=(s,e)=>select();parent.Children.Add(b);return b;
        }
        public WindowController(string packRoot,string gamePath,string language,bool reduced,Options selection=null,Preferences preferences=null) {
            this.preferences=preferences;
            studio=StudioStore.Open(preferences);
            engine=new Engine(packRoot);assets=Path.Combine(packRoot,"app","assets");game=gamePath;lang=language;noMotion=reduced||!SystemParameters.ClientAreaAnimation;
            Motion.Reduced=noMotion;LiquidGlass.ShaderPath=Path.Combine(packRoot,"app","shaders","liquidglass.ps");
            string strings=Path.Combine(packRoot,"app","en.json");english=File.Exists(strings)?new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(strings)):new Dictionary<string,string>();
            string xaml=String.Join("\n",Directory.GetFiles(Path.Combine(packRoot,"app","xaml"),"*.xaml").OrderBy(p=>p).Select(File.ReadAllText));
            string spring=SpringEase.SettleTime(new SpringParams(0.38,0.78)).ToString(@"h\:mm\:ss\.fff",System.Globalization.CultureInfo.InvariantCulture);
            xaml=xaml.Replace("{SPRING}",noMotion?"0:0:0":spring).Replace("{FADE}",noMotion?"0:0:0":"0:0:0.14").Replace("{ASM}",typeof(WindowController).Assembly.GetName().Name);
            xaml=Appearance(xaml);
            var xml=new XmlDocument();xml.LoadXml(xaml);
            if(lang=="en")foreach(XmlElement element in xml.SelectNodes("//*"))foreach(XmlAttribute a in element.Attributes)if(english.ContainsKey(a.Value))a.Value=L(a.Value);
            foreach(XmlElement element in xml.SelectNodes("//*[@Tag='Bullet'][@Text]"))element.SetAttribute("Text",element.GetAttribute("Text").StartsWith("• ")?element.GetAttribute("Text").Substring(2).Replace(" —"," —"):element.GetAttribute("Text"));
            using(var reader=new XmlNodeReader(xml))Window=(Window)XamlReader.Load(reader);
            Window.MaxHeight=Math.Max(560,SystemParameters.WorkArea.Height-8);Window.Width=Math.Min(1200,SystemParameters.WorkArea.Width);
            // The controller is constructed before Application.Run, which normally installs
            // this context. Early asynchronous gallery loads must also resume on the UI thread.
            if(!(SynchronizationContext.Current is DispatcherSynchronizationContext))
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Window.Dispatcher));
            Theme=new ThemeAnimator(Window,UI<Border>("Tint"),UI<Border>("Card"),UI<Image>("ThemeArt"),noMotion,light);
            Window.SourceInitialized+=(s,e)=>WindowFrame.Apply(Window);
            ConfigureGlass();
            UI<Image>("ThemeArt").Source=Image("theme_zors.jpg");UI<Image>("BeforeImage").Source=Image("crosshair_vanilla.png");UI<Image>("IconScene").Source=BattleFrame();UI<Image>("AuthorAvatar").Source=Image("author-full.png");UI<Image>("MatchroomIcon").Source=Image("app_matchroom.png");UI<Image>("KadrIcon").Source=Image("app_kadr.png");
            UI<Image>("AuthorAvatar").SizeChanged+=(s,e)=>{var a=UI<Image>("AuthorAvatar");a.Clip=new RectangleGeometry(new Rect(0,0,a.ActualWidth,a.ActualHeight));};
            foreach(string id in Engine.LayoutIds){string key=id;layouts[id]=Choice(UI<Panel>("LayoutPicker"),"LayoutSeg",L(layoutNames[id]),"HUD",id,()=>SelectLayout(key));layouts[id].Content=HudCard(id,L(layoutNames[id]));}
            foreach(string id in Engine.SkinIds){string key=id;var b=Choice(UI<StackPanel>("Skins"),"SkinChip",L(skinNames[id]),"Skin",id,()=>{skin=key;UpdateSkinNote();UpdateSummary();});b.Tag=Image("skin_"+id+".png");b.ToolTip=L(skinNames[id]);skins[id]=b;}
            foreach(var pair in new Dictionary<string,string>{{"scene","Бой"},{"bg_sky","Небо"},{"bg_rocks","Скалы"},{"bg_fire","Огонь"}}){string key=pair.Key;var b=Choice(UI<StackPanel>("Scenes"),"SceneSeg",L(pair.Value),"Scene",key,()=>{var scene=key=="scene"?BattleFrame():Image(key+".png");UI<Image>("SceneBefore").Source=scene;UI<Image>("SceneAfter").Source=scene;});if(key=="scene")b.IsChecked=true;}
            foreach(var pair in crossNames){if(!engine.Crosshairs.Contains(pair.Key))continue;string key=pair.Key;var b=Choice(UI<Panel>("Tiles"),"Tile",L(pair.Value),"Crosshair",key,()=>{cross=key;UpdateCross();UpdateSummary();});b.Tag=Image("crosshair_"+key+".png");b.ToolTip=L(pair.Value);tiles[key]=b;}
            foreach(var pair in Engine.Colors){string key=pair.Key;var b=Choice(UI<StackPanel>("Swatches"),"Swatch",null,"Colour",key,()=>{color=key;UpdateCross();});b.Background=(Brush)new BrushConverter().ConvertFrom("#"+pair.Value);b.ToolTip=L(colorNames[key]);AutomationProperties.SetName(b,L("Цвет: ")+L(colorNames[key]));swatches[key]=b;}
            MakeIcons();
            BindTimer("ReloadTimer");BindTimer("BuildTimer");
            SelectionPill.Attach(UI<StackPanel>("Scenes"),UI<FrameworkElement>("ScenePill"),false);
            SelectionPill.Attach(UI<StackPanel>("LangPicker"),UI<FrameworkElement>("LangPill"),false);
            InitCursor(selection);
            foreach(string id in BackgroundImage.PresetIds){
                string key=id;var content=new StackPanel();
                var picture=new Squircle{Height=100,Radius=8,ClipChild=true,Child=new Image{Source=Bitmap(BackgroundImage.PresetFile(assets,id,false)),Stretch=Stretch.UniformToFill}};
                content.Children.Add(picture);content.Children.Add(new TextBlock{Text=BackgroundPresetTitle(id),Margin=new Thickness(2,7,2,0),FontSize=11.5,TextAlignment=TextAlignment.Center});
                var button=new Button{Content=content,Tag=id,Style=(Style)UI<Panel>("BackgroundPresets").FindResource("BackgroundPreset")};
                AutomationProperties.SetName(button,BackgroundPresetTitle(id));AutomationProperties.SetAutomationId(button,"BackgroundPreset-"+id);
                button.Click+=(s,e)=>{try{SelectBackgroundPreset(key);}catch(Exception ex){Text("BackgroundStatus",L("Не удалось открыть изображение. ")+L(ex.Message));}};
                UI<Panel>("BackgroundPresets").Children.Add(button);
            }
            UI<CheckBox>("BackgroundLogoSwitch").Click+=(s,e)=>{UpdateBackgroundLogo();UpdateSummary();};
            if(selection!=null)UI<CheckBox>("BackgroundLogoSwitch").IsChecked=selection.BackgroundLogo;
            UI<Button>("ChooseMenuBackground").Click+=(s,e)=>ChooseBackground(false);
            UI<Button>("ChooseScreensBackground").Click+=(s,e)=>ChooseBackground(true);
            UI<Button>("CropMenuBackground").Click+=(s,e)=>EditBackground(false);
            UI<Button>("CropScreensBackground").Click+=(s,e)=>EditBackground(true);
            UI<Button>("ClearMenuBackground").Click+=(s,e)=>SetBackground(false,null,null);
            UI<Button>("ClearScreensBackground").Click+=(s,e)=>SetBackground(true,null,null);
            UI<CheckBox>("RestoreBackgroundSwitch").Click+=(s,e)=>{if(On("RestoreBackgroundSwitch")){SetBackground(false,null,null);SetBackground(true,null,null);}UpdateSummary();};
            if(selection!=null){SetBackground(false,selection.MenuBackground,selection.MenuBackground==null?null:L("Выбранное изображение"));SetBackground(true,selection.ScreensBackground,selection.ScreensBackground==null?null:L("Выбранное изображение"));menuSource=selection.MenuBackgroundSource??selection.MenuBackground;screensSource=selection.ScreensBackgroundSource??selection.ScreensBackground;menuCrop=ReadCrop(selection.MenuCrop);screensCrop=ReadCrop(selection.ScreensCrop);UI<CheckBox>("RestoreBackgroundSwitch").IsChecked=selection.RestoreBackground;}
            else{SetBackground(false,null,null);SetBackground(true,null,null);}
            foreach(string nav in NavNames) {var b=UI<RadioButton>(nav);b.Checked+=(s,e)=>ShowPage((string)b.Tag);}
            UI<StackPanel>("Nav").SizeChanged+=(s,e)=>SelectionPill.Place(UI<StackPanel>("Nav"),UI<FrameworkElement>("NavPill"),false,false);
            UI<Slider>("SizeSlider").ValueChanged+=(s,e)=>UpdateCross();
            UI<CheckBox>("HudSwitch").Click+=(s,e)=>{BuildCursorFiles();UpdateCursor();};UI<CheckBox>("CrossSwitch").Click+=(s,e)=>UpdateCross();UI<CheckBox>("IntroSwitch").Click+=(s,e)=>UpdateSummary();
            UI<Button>("IconsReset").Click+=(s,e)=>{foreach(var slider in iconSliders.Values.Concat(iconSizeSliders.Values))slider.Value=100;SetTimer("ReloadTimer",100);SetTimer("BuildTimer",100);};
            // Ignore the second click when an action changes the page under the pointer.
            foreach(string id in new[]{"InstallBtn","BackBtn","RestoreBtn","DoneBtn"})
                UI<Button>(id).PreviewMouseLeftButtonDown+=(s,e)=>{if(e.ClickCount>1)e.Handled=true;};
            Window.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&e.IsRepeat)e.Handled=true;};
            UI<Button>("InstallBtn").Click+=async(s,e)=>{
                if(busy||advancing||!UI<Button>("InstallBtn").IsEnabled||SheetView.OpenSheets(Window).Any())return;
                int step=Array.IndexOf(Steps,Page);
                if(step>=0&&step<Steps.Length-1){
                    // Accept the displayed choices even if the next page changes the selection.
                    acceptedSteps.Add(Page);
                    advancing=true;
                    GoTo(Steps[step+1]);
                    await Dispatcher.Yield(DispatcherPriority.Background);
                    advancing=false;
                    return;
                }
                if(CanInstall)await Review(false,false);
            };
            UI<Button>("ReviewBtn").Content=T("Состав","Review");
            UI<Button>("ReviewBtn").ToolTip=T("Выбрать, что установить","Choose what to install");
            UI<Button>("ReviewBtn").Click+=async(s,e)=>await Review(false);
            UI<Button>("RestoreBtn").Click+=async(s,e)=>await Review(true);
            UI<Button>("LaunchBtn").Click+=(s,e)=>LaunchGame();
            UI<Button>("DoneBtn").Click+=(s,e)=>Window.Close();UI<Button>("CloseLight").Click+=(s,e)=>Window.Close();UI<Button>("MinLight").Click+=(s,e)=>Window.WindowState=WindowState.Minimized;
            UI<Button>("BackBtn").Click+=async(s,e)=>{
                if(busy)return;
                if(Page=="WorkPage"){
                    if(!UI<Button>("DoneBtn").IsVisible)return;
                    Visible("DoneBtn",false);
                    UI<StackPanel>("Nav").IsEnabled=true;
                    UI<Button>("ChangeFolder").IsEnabled=true;
                    ShowPage(lastPage);
                    Ready=Refresh(preserveSelection:lastPage!="BackupPage");
                    await Ready;
                    if(appliedOnLastRun)StartTracking();
                    return;
                }
                if(visited.Count>0){goingBack=true;GoTo(visited.Pop());goingBack=false;}
            };
            UI<Button>("ChangeFolder").Click+=async(s,e)=>{using(var dialog=new System.Windows.Forms.FolderBrowserDialog{SelectedPath=game??"",Description=L("Выбрать папку игры")})if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK){game=dialog.SelectedPath;tracking=false;Ready=Refresh();await Ready;StartTracking();}};
            UI<Button>("FullScreenBtn").Click+=(s,e)=>OpenViewer();UI<Border>("HudShot").MouseLeftButtonUp+=(s,e)=>OpenViewer();
            UI<Button>("PhotoPrevious").Click+=(s,e)=>StepShot(-1);UI<Button>("PhotoNext").Click+=(s,e)=>StepShot(1);
            UI<Button>("LayoutLink").Click+=(s,e)=>OpenUrl(Layout=="tactical"?"https://www.youtube.com/@robber_fox/videos":Layout=="zors"?"https://steamcommunity.com/profiles/76561199099877561":"https://steamcommunity.com/sharedfiles/filedetails/?id=3750502564");
            UI<Button>("CustomizationBtn").Click+=(s,e)=>{var dialog=new CustomizationDialog(Window,customization,Layout,lang=="en",assets);if(dialog.ShowDialog()==true){customization=dialog.Value.Clone();customizationChosen=true;ShowLive();UpdateSummary();}};
            UI<Button>("AuthorLink").Click+=(s,e)=>OpenUrl(Matchroom.Author);UI<Button>("MatchroomPage").Click+=(s,e)=>OpenUrl(Matchroom.Page);
            UI<Button>("KadrPage").Click+=(s,e)=>OpenUrl(Matchroom.KadrPage);
            foreach(var app in new[]{Tuple.Create("MatchroomDownload","MatchroomProgress","MatchroomStatus",Matchroom.Repo),Tuple.Create("KadrDownload","KadrProgress","KadrStatus",Matchroom.KadrRepo)}){
                var item=app;
                UI<Button>(item.Item1).Click+=async(s,e)=>{
                    var button=UI<Button>(item.Item1);var bar=UI<ProgressBar>(item.Item2);button.IsEnabled=false;bar.Value=0;bar.Visibility=Visibility.Visible;Text(item.Item3,L("Скачиваю…"));
                    try{string file=await Matchroom.Download(p=>Window.Dispatcher.BeginInvoke(new Action(()=>bar.Value=p)),null,item.Item4);Text(item.Item3,L("Скачано в «Загрузки»: ")+Path.GetFileName(file));Process.Start("explorer.exe","/select,\""+file+"\"");}
                    catch(Exception ex){Text(item.Item3,L(ex.Message));}
                    finally{button.IsEnabled=true;bar.Visibility=Visibility.Collapsed;}
                };
            }
            UI<Button>("UpdateLink").Click+=(s,e)=>DownloadUpdate();
            UI<Button>("ToastUpdate").Click+=(s,e)=>DownloadUpdate();
            UI<Button>("ToastLater").Click+=(s,e)=>{updateDismissed=true;RefreshToast();};
            UI<LiquidGlass>("UpdateToast").Source=UI<FrameworkElement>("Backdrop");
            Action<Window> sheets=w=>{if(w==Window)RefreshToast();};SheetView.OpenChanged+=sheets;Window.Closed+=(s,e)=>SheetView.OpenChanged-=sheets;
            UI<Button>("CheckUpdateBtn").Content=lang=="en"?"Check for updates":"Проверить обновления";
            UI<Button>("FeedbackBtn").Content=lang=="en"?"Report a bug":"Сообщить об ошибке";
            UI<Button>("CheckUpdateBtn").Click+=(s,e)=>CheckUpdates(true);
            UI<Button>("FeedbackBtn").Click+=(s,e)=>{
                var o=Selection();string info="version="+typeof(Program).Assembly.GetName().Version+"; layout="+Layout+"; language="+lang;
                if(o.Customization!=null)info+="; resources="+o.Customization.Resources+"; cards="+o.Customization.Cards+"; background="+o.Customization.Background+"; hue="+o.Customization.Hue+"; white="+o.Customization.White;
                new FeedbackDialog(Window,engine.PackRoot,info,lang=="en").ShowDialog();
            };
            UI<RadioButton>(lang=="en"?"LangEn":"LangRu").IsChecked=true;
            UI<RadioButton>("LangEn").Click+=(s,e)=>SwitchLanguage("en");UI<RadioButton>("LangRu").Click+=(s,e)=>SwitchLanguage("ru");
            Window.KeyDown+=(s,e)=>{if(e.Key!=Key.Escape)return;var sheet=SheetView.OpenSheets(Window).LastOrDefault();if(sheet!=null)sheet.Close();else Window.Close();};
            Window.Closing+=(s,e)=>{if(busy){e.Cancel=true;Text("WorkText",L("Устанавливаю…"));return;}foreach(var sheet in SheetView.OpenSheets(Window))sheet.Close();if(SheetView.OpenSheets(Window).Any()){e.Cancel=true;return;}if(!replacingWindow)SavePreferences();};
            swatches[selection==null?"white":selection.ColorChoice??selection.Color].IsChecked=true;
            if(selection!=null&&selection.Customization!=null){customization=selection.Customization.Clone();customizationChosen=true;}
            string chosenCross=selection==null?"cross":selection.CrosshairChoice??selection.Crosshair??"cross";
            if(!tiles.ContainsKey(chosenCross))chosenCross="cross";tiles[chosenCross].IsChecked=true;
            UI<Slider>("SizeSlider").Value=selection==null?100:selection.Size;
            layouts[selection==null?"compact":selection.Layout].IsChecked=true;
            UI<RadioButton>("NavHud").IsChecked=true;
            initializing=false;
            SetupStudio();
            Window.Loaded+=async(s,e)=>{Animate(UI<UIElement>("Shell"),UIElement.OpacityProperty,1,220);SlideIn();Ready=Refresh();await Ready;if(selection!=null){UI<CheckBox>("HudSwitch").IsChecked=selection.Hud&&UI<CheckBox>("HudSwitch").IsEnabled;skins[selection.Skin].IsChecked=true;UI<CheckBox>("ClickThroughSwitch").IsChecked=selection.ClickThrough;UI<CheckBox>("CrossSwitch").IsChecked=selection.Crosshair!=null;UI<CheckBox>("IntroSwitch").IsChecked=selection.SkipIntro;SetIconValues(selection.Icons,selection.IconSizes);SetTimers(selection.Timers);UpdateCross();UpdateSummary();}if(PreferredPage!=null)foreach(string nav in NavNames)if((string)UI<RadioButton>(nav).Tag==PreferredPage&&nav!="NavBackup")UI<RadioButton>(nav).IsChecked=true;StartTracking();CheckUpdates();};
        }
        readonly Stack<string> visited=new Stack<string>();
        bool goingBack;
        static readonly string[] Steps={"HudPage","CrossPage","CursorPage","IconsPage","BackgroundPage"};
        readonly HashSet<string> acceptedSteps=new HashSet<string>();
        bool advancing;
        bool CanInstall {get{return Page==Steps[Steps.Length-1];}}
        void GoTo(string page) {foreach(string nav in NavNames)if((string)UI<RadioButton>(nav).Tag==page)UI<RadioButton>(nav).IsChecked=true;}
        static readonly string[] NavNames={"NavHud","NavCross","NavCursor","NavIcons","NavBackground","NavBackup","NavAbout"};
        static readonly string[] PageNames={"HudPage","CrossPage","CursorPage","IconsPage","BackgroundPage","BackupPage","AboutPage"};
        // Glass only where a picture is really behind it: the scene picker over the crosshair preview.
        void ConfigureGlass() {
            var glass=UI<LiquidGlass>("SceneGlass");
            glass.Source=UI<FrameworkElement>("CrossAfterStage");glass.Tint=Color.FromArgb(120,18,18,22);glass.FallbackFill=Sheet.Colour("#2A2A2E");
            glass.BlurRadius=14;glass.Refraction=12;glass.Bezel=10;glass.Saturation=1.6;glass.ShadowEnabled=false;
        }
        // A clean battle frame from the bundled screenshots (no HUD, no cursor): the stage behind the previews.
        BitmapSource battleFrame;
        BitmapSource BattleFrame() {
            if(battleFrame!=null)return battleFrame;
            string dir=Path.Combine(assets,"gallery","tactical");
            var full=Directory.Exists(dir)?Bitmap(Directory.GetFiles(dir).OrderBy(p=>p).First()):Image("scene.png");
            var crop=new CroppedBitmap(full,new Int32Rect(0,0,full.PixelWidth*5/8,full.PixelHeight*5/8));crop.Freeze();
            return battleFrame=crop;
        }
        readonly Dictionary<string,BitmapSource> composedShots=new Dictionary<string,BitmapSource>();
        // Old HUD screenshots are only the bottom strip: put them where the strip sits on screen.
        BitmapSource FullFrame(string path,BitmapSource shot) {
            if(shot.PixelWidth<shot.PixelHeight*3)return shot;
            BitmapSource done;if(composedShots.TryGetValue(path,out done))return done;
            var visual=new DrawingVisual();RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
            using(var dc=visual.RenderOpen()){
                dc.DrawImage(BattleFrame(),new Rect(0,0,1600,900));
                double height=1600.0*shot.PixelHeight/shot.PixelWidth;
                dc.DrawImage(shot,new Rect(0,900-height,1600,height));
            }
            var result=new RenderTargetBitmap(1600,900,96,96,PixelFormats.Pbgra32);result.Render(visual);result.Freeze();
            composedShots[path]=result;return result;
        }
        // Each HUD is picked by how it looks in a match.
        FrameworkElement HudCard(string id,string title) {
            string file=Path.Combine(assets,"hud_photo_4.png");
            string dir=Path.Combine(assets,"gallery",id);
            if(id!="compact"&&Directory.Exists(dir)){
                var shots=Directory.GetFiles(dir).OrderBy(p=>p).ToArray();
                if(shots.Length>0)file=id=="zors"&&shots.Length>2?shots[2]:shots[0];
            }
            var picture=new BitmapImage();picture.BeginInit();picture.CacheOption=BitmapCacheOption.OnLoad;picture.DecodePixelWidth=292;picture.UriSource=new Uri(file);picture.EndInit();picture.Freeze();
            var card=new StackPanel();
            var frame=new Squircle{Radius=11,ClipChild=true,Child=new Image{Source=picture,Stretch=Stretch.UniformToFill}};
            frame.SizeChanged+=(s,e)=>{if(e.WidthChanged)frame.Height=Math.Round(frame.ActualWidth*9/16);};
            if(!noMotion){
                var zoom=new ScaleTransform();frame.RenderTransform=zoom;frame.RenderTransformOrigin=new Point(.5,.5);
                card.MouseEnter+=(s,e)=>{Motion.To(zoom,ScaleTransform.ScaleXProperty,1.035,Springs.Page);Motion.To(zoom,ScaleTransform.ScaleYProperty,1.035,Springs.Page);};
                card.MouseLeave+=(s,e)=>{Motion.To(zoom,ScaleTransform.ScaleXProperty,1,Springs.Page);Motion.To(zoom,ScaleTransform.ScaleYProperty,1,Springs.Page);};
            }
            card.Children.Add(frame);
            card.Children.Add(new TextBlock{Text=title,FontSize=12,TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,7,0,0)});
            return card;
        }
        // What the Install button will do, as chips; each one leads to its section.
        void ShowLoadout(Options o,List<Change> choices) {
            var panel=UI<StackPanel>("Loadout");panel.Children.Clear();
            var pending=choices.Where(c=>c.Enabled).ToList();
            bool hud=pending.Any(c=>c.Page=="HudPage"),aim=pending.Any(c=>c.Page=="CrossPage"),pointer=pending.Any(c=>c.Page=="CursorPage");
            Chip(panel,"NavHud","HUD",hud?L(layoutNames[Layout]):L("как есть"),hud);
            Chip(panel,"NavCross",L("Прицел"),aim?L(crossNames[cross])+" · "+o.Size+"%":L("как есть"),aim);
            bool hudCursors=hud&&o.Cursor==null&&!cursorInGame&&HudBringsCursors;
            Chip(panel,"NavCursor",L("Курсор"),pointer?(o.Cursor=="original"?L("восстановить"):CursorTitle(o.Cursor)):hudCursors?L("от HUD"):L("как есть"),pointer||hudCursors);
            int icons=pending.Count(c=>c.Page=="IconsPage");
            if(icons>0)Chip(panel,"NavIcons",L("Иконки"),String.Format(L("{0} изм."),icons),true);
            var art=pending.Where(c=>c.Page=="BackgroundPage").ToList();
            if(art.Count>0)Chip(panel,"NavBackground",L("Фоны"),o.RestoreBackground?L("восстановить"):art.Count==2?T("Меню и лобби","Menu and lobby"):art[0].Name,true);
        }
        void Chip(Panel panel,string nav,string label,string value,bool active) {
            var text=new StackPanel();
            text.Children.Add(new TextBlock{Text=label,FontSize=10.5,Foreground=(Brush)Window.FindResource("Tertiary")});
            text.Children.Add(new TextBlock{Text=value,FontSize=12,MaxWidth=nav=="NavBackground"?118:144,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=(Brush)Window.FindResource(active?"Label":"SecondaryText")});
            var chip=new Button{Style=(Style)Window.FindResource("LoadoutChip"),Content=text,ToolTip=label+": "+value};
            AutomationProperties.SetName(chip,label+": "+value);chip.Click+=(s,e)=>{if(!busy)UI<RadioButton>(nav).IsChecked=true;};
            panel.Children.Add(chip);
        }
        void SlideIn() {
            if(noMotion)return;
            if(dockShown)Motion.From(UI<TranslateTransform>("DockY"),TranslateTransform.YProperty,60,0,Springs.Slide);
        }
        bool dockShown=true;
        // The action bar slides out of the way on pages that have nothing to apply.
        void ShowDock(bool show) {
            var bar=UI<Border>("FooterRule");var shift=UI<TranslateTransform>("DockY");
            if(show==dockShown)return;dockShown=show;bar.IsHitTestVisible=show;
            if(noMotion||!Window.IsLoaded){Motion.Set(shift,TranslateTransform.YProperty,show?0:80);Motion.Set(bar,UIElement.OpacityProperty,show?1:0);return;}
            Motion.To(shift,TranslateTransform.YProperty,show?0:80,Springs.Slide);
            Motion.To(bar,UIElement.OpacityProperty,show?1:0,Springs.Page);
        }
        byte[] menuBackground, screensBackground,menuSource,screensSource;
        Int32Rect? menuCrop,screensCrop;
        static int[] SaveCrop(Int32Rect? frame){return frame.HasValue?new[]{frame.Value.X,frame.Value.Y,frame.Value.Width,frame.Value.Height}:null;}
        static Int32Rect? ReadCrop(int[] data){return data!=null&&data.Length==4?(Int32Rect?)new Int32Rect(data[0],data[1],data[2],data[3]):null;}
        string BackgroundPresetTitle(string id){return id=="sunset"?L("Горный закат"):id=="grib"?L("Грибной лес"):"Zors.o";}
        public void SelectBackgroundPreset(string id) {
            string main=BackgroundImage.PresetFile(assets,id,false),screens=BackgroundImage.PresetFile(assets,id,true);
            byte[] mainData=BackgroundImage.Encode(main),screensData=main==screens?mainData:BackgroundImage.Encode(screens);
            string title=BackgroundPresetTitle(id);
            SetBackground(false,mainData,title);SetBackground(true,screensData,title);
            foreach(Button button in UI<Panel>("BackgroundPresets").Children){if((string)button.Tag==id)button.SetResourceReference(Control.BorderBrushProperty,"Accent");else button.BorderBrush=Brushes.Transparent;}
            Text("BackgroundStatus","");
        }
        public void SetBackground(bool screens,byte[] data,string name) {
            var preview=data==null?null:BackgroundImage.Preview(data);
            if(screens){screensBackground=data;screensSource=data;screensCrop=null;}else{menuBackground=data;menuSource=data;menuCrop=null;}
            foreach(Button button in UI<Panel>("BackgroundPresets").Children)button.BorderBrush=Brushes.Transparent;
            string prefix=screens?"Screens":"Menu";
            UI<Image>(prefix+"BackgroundPreview").Source=preview;
            if(!screens)UpdateBackgroundLogo();
            Text(prefix+"BackgroundName",name??L("Без изменений"));
            UI<TextBlock>(prefix+"BackgroundName").ToolTip=name;
            UI<Button>("Clear"+prefix+"Background").IsEnabled=data!=null;
            UI<Button>("Crop"+prefix+"Background").IsEnabled=data!=null;
            if(data!=null)UI<CheckBox>("RestoreBackgroundSwitch").IsChecked=false;
            UpdateSummary();
        }
        public void ApplyBackgroundCrop(bool screens,Int32Rect? frame){
            byte[] source=screens?screensSource:menuSource;if(source==null)throw new InvalidOperationException("Изображение не выбрано.");
            byte[] data=frame.HasValue?BackgroundImage.Crop(source,frame.Value):source;
            string prefix=screens?"Screens":"Menu";string name=UI<TextBlock>(prefix+"BackgroundName").ToolTip as string;
            SetBackground(screens,data,name);
            if(screens){screensSource=source;screensCrop=frame;}else{menuSource=source;menuCrop=frame;}
        }
        void EditBackground(bool screens){
            byte[] source=screens?screensSource:menuSource;if(source==null)return;
            var dialog=new BackgroundCropDialog(Window,source,lang=="en",screens?screensCrop:menuCrop);
            if(dialog.ShowDialog()==true)ApplyBackgroundCrop(screens,dialog.UseOriginal?(Int32Rect?)null:dialog.Frame);
        }
        void UpdateBackgroundLogo() {
            byte[] data=menuBackground;
            if(data!=null&&On("BackgroundLogoSwitch"))data=BackgroundImage.AddLogo(data,engine.Payload(@"backgrounds\forts-logo.png"));
            UI<Image>("MenuBackgroundPreview").Source=data==null?null:BackgroundImage.Preview(data);
        }
        void ChooseBackground(bool screens) {
            var dialog=new Microsoft.Win32.OpenFileDialog{Title=L(screens?"Лобби и другие экраны":"Главное меню"),Filter="PNG, JPG, BMP|*.png;*.jpg;*.jpeg;*.bmp",CheckFileExists=true};
            if(dialog.ShowDialog(Window)!=true)return;
            try{byte[] source=BackgroundImage.Encode(dialog.FileName);var crop=new BackgroundCropDialog(Window,source,lang=="en");if(crop.ShowDialog()!=true)return;SetBackground(screens,source,Path.GetFileName(dialog.FileName));if(!crop.UseOriginal)ApplyBackgroundCrop(screens,crop.Frame);Text("BackgroundStatus","");}
            catch(Exception e){Text("BackgroundStatus",L("Не удалось открыть изображение. ")+L(e.Message));}
        }
        void BindTimer(string id) {
            var toggle=UI<CheckBox>(id+"Switch");
            var slider=UI<Slider>(id+"Scale");
            var sample=UI<StackPanel>(id+"Sample");
            AutomationProperties.SetName(slider,L("Размер таймера")+" · "+AutomationProperties.GetName(toggle));
            Action update=()=>{
                double factor=slider.Value/100.0;
                sample.RenderTransform=new ScaleTransform(factor,factor);
                sample.Visibility=toggle.IsChecked==true?Visibility.Visible:Visibility.Hidden;
                Text(id+"Value",toggle.IsChecked==true?(int)slider.Value+"%":L("Выкл."));
                UpdateSummary();
            };
            toggle.Checked+=(s,e)=>update();toggle.Unchecked+=(s,e)=>update();slider.ValueChanged+=(s,e)=>update();
        }
        int TimerValue(string id){return On(id+"Switch")?(int)UI<Slider>(id+"Scale").Value:0;}
        void SetTimer(string id,int value){
            if(value>0)UI<Slider>(id+"Scale").Value=value;
            UI<CheckBox>(id+"Switch").IsChecked=value>0;
        }
        void SetTimers(Dictionary<string,int> timers){
            int value;
            if(timers.TryGetValue("reload_timer",out value))SetTimer("ReloadTimer",value);
            if(timers.TryGetValue("build_timer",out value))SetTimer("BuildTimer",value);
        }
        static Grid IconRow(Thickness margin) {
            var row=new Grid{Margin=margin};
            foreach(double width in new[]{40,120,0,44,22,0,44})row.ColumnDefinitions.Add(new ColumnDefinition{Width=width==0?new GridLength(1,GridUnitType.Star):new GridLength(width)});
            return row;
        }
        Slider AddIconSlider(Grid row,int column,string id,string name,Action<double> preview) {
            var slider=new Slider{Minimum=column==2?0:10,Maximum=100,Value=100,TickFrequency=5,IsSnapToTickEnabled=true,Height=30,Style=(Style)Window.FindResource("SizeRange")};
            AutomationProperties.SetName(slider,name);AutomationProperties.SetAutomationId(slider,id);
            Grid.SetColumn(slider,column);row.Children.Add(slider);
            var value=new TextBlock{Text="100%",TextAlignment=TextAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
            Grid.SetColumn(value,column+1);row.Children.Add(value);
            slider.ValueChanged+=(s,e)=>{value.Text=((int)slider.Value)+"%";preview(slider.Value/100);UpdateSummary();};
            return slider;
        }
        void MakeIcons() {
            var rows=UI<StackPanel>("IconRows");
            var headers=IconRow(new Thickness(12,8,12,0));
            var opacity=new TextBlock{Text=L("Непрозрачность"),Style=(Style)Window.FindResource("RowNote")};
            var size=new TextBlock{Text=L("Размер"),Style=(Style)Window.FindResource("RowNote")};
            Grid.SetColumn(opacity,2);headers.Children.Add(opacity);
            Grid.SetColumn(size,5);headers.Children.Add(size);
            rows.Children.Add(headers);
            foreach(string id in Engine.IconIds){
                var row=IconRow(new Thickness(12,0,12,0));
                var image=new Image{Width=30,Height=30,HorizontalAlignment=HorizontalAlignment.Left};row.Children.Add(image);iconImages[id]=image;
                string name=L(iconNames[id]);
                var label=new TextBlock{Text=name,FontWeight=FontWeights.Medium,VerticalAlignment=VerticalAlignment.Center};
                Grid.SetColumn(label,1);row.Children.Add(label);
                var scale=new ScaleTransform(1,1);
                var preview=new Image{Width=46,Height=46,Margin=new Thickness(18,0,18,0),RenderTransform=scale,RenderTransformOrigin=new Point(0.5,0.5)};
                UI<StackPanel>("IconPreview").Children.Add(preview);iconPreviews[id]=preview;
                iconSliders[id]=AddIconSlider(row,2,"Opacity-"+id,L("Непрозрачность")+" · "+name,
                    factor=>{preview.Opacity=factor;image.Opacity=Math.Max(factor,0.35);});
                iconSizeSliders[id]=AddIconSlider(row,5,"IconSize-"+id,L("Размер")+" · "+name,
                    factor=>scale.ScaleX=scale.ScaleY=factor);
                rows.Children.Add(row);
            }
        }
        void SetIconValues(Dictionary<string,int> opacity,Dictionary<string,int> sizes) {
            foreach(var p in opacity)iconSliders[p.Key].Value=p.Value;
            foreach(var p in sizes)iconSizeSliders[p.Key].Value=p.Value;
        }
        void UpdateIconArt(string layout) {
            if(iconArtLayout==layout)return;
            foreach(string id in Engine.IconIds){
                var bmp=Image("icon_"+layout+"_"+id+".png");
                iconImages[id].Source=bmp;iconPreviews[id].Source=bmp;
            }
            iconArtLayout=layout;
        }
        public void SelectLayout(string key) {
            if(comparing)CompareHud(false);
            if(layouts[key].IsChecked!=true){layouts[key].IsChecked=true;return;}
            Visible("LiveHost",false);UI<Button>("LiveBtn").Content=T("Мой HUD","My HUD");Visible("LiveBtn",Engine.CanCustomize(key));Layout=key;UI<Image>("ThemeArt").Source=Image(key=="grib"?"theme_grib.png":"theme_zors.jpg");Theme.Apply(key);Text("HudTitle",L(layoutNames[key]));Visible("CustomizationBtn",Engine.CanCustomize(key));
            if(!customizationChosen)customization=new HudCustomization{Background=key=="tactical"?100:0};
            Text("LayoutTitle",L(key=="compact"?"Starkoff · наш":key=="zors"?"Zors.o · фиолетовая тема":"Minimalist · автор nutellafish"));
            Text("LayoutText",L(key=="compact"?"Ресурсы «запас / лимит» по центру, кнопки в один ряд, иконки на 20% меньше.":key=="zors"?"Наш компактный HUD в космическом фиолетовом: кнопки, вкладки, командир, реактор, иконки и прицел; фон меню и заставка от Zors.o.":"Прозрачный минимальный интерфейс; убранные кнопки нажимаются горячими клавишами."));
            if(key=="compact")Text("LayoutText",L("Кнопки в один ряд. Расположение ресурсов, размер карточек, фон и цвет выбираются в настройках HUD."));
            Visible("SkinRow",key=="compact");Visible("SkinSep",key=="compact");Visible("LayoutLink",key!="compact"&&key!="grib");
            Visible("MiniWarn",key=="minimalist");
            UI<Button>("LayoutLink").Content=L(key=="zors"?"Профиль Steam":"Мастерская Steam");UpdateSkinNote();
            if(key=="tactical"){
                Text("LayoutTitle",L("Тактический · по HUD RobberFox"));
                Text("LayoutText",L("Плоские тёмно-синие боковые панели, свободный центр. Расположение ресурсов, фон, масштаб и оттенок настраиваются."));
                UI<Button>("LayoutLink").Content="RobberFox · YouTube";
                Text("ZorsMenuText",L("Тема по HUD RobberFox. Скриншоты из игры."));
            }
            if(key=="grib"){
                Text("LayoutTitle","♂ True Grib Version ♂");
                Text("LayoutText",L("Мухоморные вкладки, лесные панели и грибной прицел. 100% гриб. Скилл в комплект не входит."));
            }
            if(!initializing&&!restoring&&key!="compact") {bool themed=key=="zors"||key=="grib";UI<CheckBox>("CrossSwitch").IsChecked=themed;if(themed)tiles[key].IsChecked=true;}
            Text("HudNote",L(Installed!=null&&Installed.Layout==key?"Уже стоит. Переустановка ничего не сломает":"Оригиналы сохраняются, вернуть можно одной кнопкой"));
            Visible("LayoutTitle",false);LoadGallery(key);UpdateCross();BuildCursorFiles();UpdateCursor();
        }
        void UpdateSkinNote() {
            Text("SkinNote",L(skinNames[skin]));
            string current=Engine.GameSkin(game,false);
            Text("ZorsHudText",current!="base"?L("• Нужен скин HUD «По умолчанию» (Настройки → Игра → Скин HUD)."):L("• Скин HUD «По умолчанию» — как нужно: вкладки, командир и реактор будут фиолетовыми."));
            Text("ZorsMenuText",L("• Для фона меню Zors.o выбери скин меню «По умолчанию» в настройках Forts."));
            Text("MiniSkin",L("• Нужен скин HUD «По умолчанию» (Настройки → Игра → Скин HUD)."));
            if(Layout=="tactical")Text("ZorsMenuText",L("Тема по HUD RobberFox. Скриншоты из игры."));
            Visible("ZorsHudText",current!="base");
            Visible("MiniSkin",current!="base");
            bool menuMismatch=Layout=="zors"&&Engine.GameSkin(game,true)!="base";
            Visible("ZorsMenuText",menuMismatch);
            Visible("ZorsWarn",Layout!="compact"&&Layout!="minimalist"&&(current!="base"||menuMismatch));
            if(Layout=="grib"){
                Text("ZorsHudText",L("• Для грибных вкладок и командира выбери скин HUD «По умолчанию» в настройках Forts."));
                Text("ZorsMenuText",L("Прицел можно выбрать отдельно. В галерее — скриншот из игры."));
            }
        }
        async void LoadGallery(string key) {
            int version=++galleryVersion;
            string dir=Path.Combine(assets,"gallery",key);
            gallery=Directory.Exists(dir)?Directory.GetFiles(dir).Where(p=>new[]{".jpg",".png"}.Contains(Path.GetExtension(p).ToLowerInvariant())).OrderBy(p=>p).ToArray():new string[0];
            if(gallery.Length==0)gallery=(key=="compact"?new[]{"hud_photo_4.png","hud_after.png","hud_photo_2.png","hud_photo_3.png"}:new[]{key=="zors"?"preview_zors.png":"minimalist_preview.jpg"}).Select(p=>Path.Combine(assets,p)).ToArray();
            UI<Button>("PhotoPrevious").IsEnabled=gallery.Length>1;UI<Button>("PhotoNext").IsEnabled=gallery.Length>1;
            try {int first=key=="zors"&&gallery.Length>2?2:0;shotIndex=first;string path=gallery[first];await Task.Run(()=>Bitmap(path));if(version!=galleryVersion||UI<Viewbox>("LiveHost").Visibility==Visibility.Visible)return;ShowShot(first);}
            catch(Exception e){if(version==galleryVersion)Text("ShotCaption",e.Message);}
        }
        async void ShowShot(int index) {
            if(index<0||index>=gallery.Length)return;Visible("LiveHost",false);UI<Button>("LiveBtn").Content=T("Мой HUD","My HUD");shotIndex=index;int version=galleryVersion;string path=gallery[index];Text("PhotoCount",(index+1)+" / "+gallery.Length);
            try {var bmp=await Task.Run(()=>Bitmap(path));if(version!=galleryVersion||shotIndex!=index||UI<Viewbox>("LiveHost").Visibility==Visibility.Visible)return;
                var brush=new ImageBrush(FullFrame(path,bmp)){Stretch=Stretch.Uniform};var target=UI<Border>("HudShot");target.Background=brush;target.BeginAnimation(UIElement.OpacityProperty,null);target.Opacity=noMotion?1:0.35;Animate(target,UIElement.OpacityProperty,1,180);
                string caption=System.Text.RegularExpressions.Regex.Replace(Path.GetFileNameWithoutExtension(path),@"^\d+\s*","");Text("ShotCaption",L(caption));Visible("ShotCaptionBox",Layout=="tactical"||Path.GetDirectoryName(path)!=assets);
            }catch(Exception e){Text("ShotCaption",e.Message);}
        }
        void OpenViewer() {
            if(gallery.Length==0)return;var viewer=new GalleryViewer(Window,gallery,shotIndex,L(layoutNames[Layout]),lang=="en",noMotion);viewer.ShowDialog();ShowShot(viewer.Index);
        }
        void StepShot(int delta){if(gallery.Length==0)return;ShowShot((shotIndex+delta+gallery.Length)%gallery.Length);}
        BitmapSource Tinted(BitmapSource bmp,string hex) {
            if(hex=="FFFFFF")return bmp;var src=new FormatConvertedBitmap(bmp,PixelFormats.Bgra32,null,0);int stride=src.PixelWidth*4;byte[] px=new byte[stride*src.PixelHeight];src.CopyPixels(px,stride,0);
            int r=Convert.ToInt32(hex.Substring(0,2),16),g=Convert.ToInt32(hex.Substring(2,2),16),b=Convert.ToInt32(hex.Substring(4,2),16);for(int i=0;i<px.Length;i+=4){px[i]=(byte)(px[i]*b/255);px[i+1]=(byte)(px[i+1]*g/255);px[i+2]=(byte)(px[i+2]*r/255);}var result=BitmapSource.Create(src.PixelWidth,src.PixelHeight,96,96,PixelFormats.Bgra32,null,px,stride);result.Freeze();return result;
        }
        void UpdateCross() {
            if(cross==null||Layout==null)return;int size=(int)UI<Slider>("SizeSlider").Value;Text("SizeValue",size+"%");
            Text("CrossNote",L(cross.StartsWith("duo_")?"Duo · белый прицел, красный центр":cross.StartsWith("neo_")?"Neo · фигурный центр, авторские цвета":"Вместо большого круглого"));
            var image=UI<Image>("AfterImage");bool enabled=On("CrossSwitch");image.Width=image.Height=enabled?128:64;
            image.Source=enabled?Tinted(Image("crosshair_"+cross+"_"+size+".png"),Engine.Colors[Engine.PreservesCrosshairColours(cross)?"white":color]):Image("crosshair_vanilla.png");
            Text("AfterLabel",enabled?L(crossNames[cross])+" · "+size+"%":L("Не меняется"));UpdateSummary();
        }
        public Options Selection() {var o=new Options{CrosshairChoice=cross,ColorChoice=color,BackgroundLogo=On("BackgroundLogoSwitch"),MenuBackground=menuBackground,ScreensBackground=screensBackground,MenuBackgroundSource=menuSource,ScreensBackgroundSource=screensSource,MenuCrop=SaveCrop(menuCrop),ScreensCrop=SaveCrop(screensCrop),RestoreBackground=On("RestoreBackgroundSwitch"),Hud=On("HudSwitch"),ClickThrough=On("ClickThroughSwitch"),Layout=Layout,Skin=skin,Crosshair=On("CrossSwitch")?cross:null,Color=Engine.PreservesCrosshairColours(cross)?"white":color,Size=(int)UI<Slider>("SizeSlider").Value,Timers=new Dictionary<string,int>{{"reload_timer",TimerValue("ReloadTimer")},{"build_timer",TimerValue("BuildTimer")}},Icons=iconSliders.ToDictionary(p=>p.Key,p=>(int)p.Value.Value),IconSizes=iconSizeSliders.ToDictionary(p=>p.Key,p=>(int)p.Value.Value),SkipIntro=On("IntroSwitch"),Customization=Engine.CanCustomize(Layout)?customization.For(Layout):null};FillCursorOptions(o);return o;}
        public void ShowPage(string name) {
            string previous=Page;Page=name;foreach(string page in PageNames.Concat(new[]{"WorkPage"}))Visible(page,page==name);
            Visible("InspectorPanel",name=="HudPage"||name=="CrossPage"||name=="CursorPage"||name=="IconsPage"||name=="BackgroundPage");
            if(previous!=name)EnterPage(previous,name);
            if(name!="HudPage"&&comparing)CompareHud(false);
            if(previous!=null&&previous!=name&&previous!="WorkPage"&&name!="WorkPage"&&!goingBack)visited.Push(previous);
            Visible("BackBtn",name!="WorkPage"&&visited.Count>0);
            int step=Array.IndexOf(Steps,name);
            Visible("UndoBtn",step>=0||CanInstall);Visible("LaunchBtn",false);
            Visible("ReviewBtn",CanInstall);
            Visible("StepCount",step>=0);
            if(step>=0)Text("StepCount",(step+1)+T(" из "," of ")+Steps.Length);
            UI<Button>("LibraryBtn").IsEnabled=name!="WorkPage";
            UI<Button>("ThemeBtn").IsEnabled=name!="WorkPage";
            UI<Button>("InstallBtn").IsDefault=false;
            UI<Button>("RestoreBtn").IsDefault=false;
            if(name!="WorkPage"){
                bool backup=name=="BackupPage",about=name=="AboutPage";
                UI<Button>("InstallBtn").Content=CanInstall?L("Установить"):L("Далее");
                Visible("InstallBtn",!backup&&!about);Visible("RestoreBtn",backup);UI<StackPanel>("Loadout").Visibility=backup||about?Visibility.Hidden:Visibility.Visible;
                foreach(string nav in NavNames){var item=UI<RadioButton>(nav);if((string)item.Tag==name){Window.UpdateLayout();SelectionPill.Place(UI<StackPanel>("Nav"),UI<FrameworkElement>("NavPill"),false,Window.IsLoaded);break;}}
            }
            ShowDock(name!="AboutPage");
            RefreshToast(); // never over a running installation
            UpdateSummary();
        }
        // Content arrives from the side the chosen tab is on.
        void EnterPage(string from,string to) {
            var page=UI<FrameworkElement>(to);
            var shift=page.RenderTransform as TranslateTransform;
            if(shift==null||shift.IsFrozen){shift=new TranslateTransform();page.RenderTransform=shift;}
            if(noMotion||!Window.IsLoaded||from==null){Motion.Set(shift,TranslateTransform.XProperty,0);Motion.Set(shift,TranslateTransform.YProperty,0);Motion.Set(page,UIElement.OpacityProperty,1);return;}
            if(to=="WorkPage"){Motion.Set(shift,TranslateTransform.XProperty,0);Motion.From(shift,TranslateTransform.YProperty,18,0,Springs.Page);}
            else{Motion.Set(shift,TranslateTransform.YProperty,0);Motion.From(shift,TranslateTransform.XProperty,Array.IndexOf(PageNames,to)>Array.IndexOf(PageNames,from)?28:-28,0,Springs.Page);}
            Motion.From(page,UIElement.OpacityProperty,0,1,Springs.Page);
        }
        void UpdateSummary() {
            if(Layout==null||iconSliders.Count!=Engine.IconIds.Length)return;
            var o=Selection();var parts=new List<string>();if(o.Hud)parts.Add("HUD «"+L(layoutNames[Layout])+"»");if(o.Crosshair!=null)parts.Add(L("Прицел")+" «"+L(crossNames[cross])+"» "+o.Size+"%");
            if(o.Cursor=="original")parts.Add(L("курсор игры назад"));else if(o.Cursor!=null)parts.Add(L("Курсор")+" «"+CursorTitle(o.Cursor)+"» "+o.CursorSize+"%");
            UpdateIconArt(o.Hud?o.Layout:Installed!=null?Installed.Layout??"compact":"compact");
            bool iconsChanged=Installed!=null&&(o.Timers.Any(p=>p.Value!=Installed.Timers[p.Key])||o.Icons.Any(p=>p.Value!=Installed.Icons[p.Key])||o.IconSizes.Any(p=>p.Value!=Installed.IconSizes[p.Key]));
            int customizedIcons=o.Timers.Count(p=>p.Value!=100)+o.Icons.Where(p=>p.Value<100).Select(p=>p.Key).Union(o.IconSizes.Where(p=>p.Value<100).Select(p=>p.Key)).Count();
            string iconCount=customizedIcons==0?"":String.Format(L("{0} изм."),customizedIcons);
            if(customizedIcons>0)parts.Add(L("иконки: ")+iconCount);else if(iconsChanged)parts.Add(L("сброс иконок"));
            if(Installed!=null&&o.SkipIntro!=Installed.SkipIntro)parts.Add(L(o.SkipIntro==true?"без заставки":"с заставкой"));
            if(o.MenuBackground!=null)parts.Add(L("Главное меню"));if(o.ScreensBackground!=null)parts.Add(L("Лобби и другие экраны"));if(o.RestoreBackground)parts.Add(L("возврат фонов"));
            Text("NavBackgroundValue",o.MenuBackground!=null||o.ScreensBackground!=null?L("Выбран"):Installed!=null&&(Installed.MenuBackground||Installed.ScreensBackground)?L("Есть"):"");
            Text("Summary",parts.Count>0?L("Будет установлено: ")+String.Join("; ",parts):L("Ничего не выбрано"));
            var choices=Pending(o);
            ShowLoadout(o,choices);
            Text("NavCursorValue",o.Cursor==null?"":o.Cursor=="original"?L("Вернуть"):CursorTitle(o.Cursor));Text("NavHudValue",o.Hud?L(layoutNames[Layout]):L("Выкл."));Text("NavCrossValue",o.Crosshair==null?L("Выкл."):L(crossNames[cross]));Text("NavIconsValue",iconCount);
            UI<Button>("CustomizationBtn").ToolTip=(customization.Resources=="corner"?L("Ресурсы справа внизу"):L("Ресурсы по центру"))+(Layout=="tactical"?" · "+customization.Cards+"% · "+CustomizationDialog.ColourLabel(Layout,customization,lang=="en"):"");
            UI<Panel>("Tiles").IsEnabled=o.Crosshair!=null;UI<Grid>("SizeControls").IsEnabled=o.Crosshair!=null;UI<Grid>("ColourControls").IsEnabled=o.Crosshair!=null&&!Engine.PreservesCrosshairColours(cross);UI<StackPanel>("Skins").IsEnabled=o.Hud;
            bool ready=CanInstall&&statusReady&&!busy&&Engine.IsGame(game);
            UI<Button>("ReviewBtn").IsEnabled=ready&&choices.Count>0;
            UI<CheckBox>("RestoreBackgroundSwitch").IsEnabled=Installed!=null&&(Installed.MenuBackground||Installed.ScreensBackground);
            UI<Button>("InstallBtn").IsEnabled=CanInstall?ready&&choices.Any(c=>c.Enabled):!busy&&Array.IndexOf(Steps,Page)>=0;
            Track();
        }
        // A check on the tiles of what the game has now; the chosen tile can be something else.
        void MarkInGame(PackStatus status) {
            Action<RadioButton,string,bool,bool> mark=(tile,title,on,keepTip)=>{
                InGame.SetIs(tile,on);
                tile.ToolTip=on?title+" · "+L("сейчас в игре"):keepTip?title:null;
            };
            foreach(var pair in layouts)mark(pair.Value,L(layoutNames[pair.Key]),status.HudInstalled&&status.Layout==pair.Key,false);
            foreach(var pair in tiles)mark(pair.Value,L(crossNames[pair.Key]),status.Crosshair==pair.Key,false);
            foreach(var pair in cursorTiles)mark(pair.Value,CursorTitle(pair.Key),status.Cursor==pair.Key,true);
        }
        async Task Refresh(bool preserveSelection=false) {
            int version=++refreshVersion;statusReady=false;UpdateSummary();
            Text("GamePath",game??L("Forts не найден"));UI<TextBlock>("GamePath").ToolTip=game;
            if(!Engine.IsGame(game)){Visible("Status",true);Text("Status",L("Forts не найден: открой вкладку «Игра» и выбери папку, где лежит Forts.exe."));UI<Button>("RestoreBtn").IsEnabled=false;return;}
            try {string selectedGame=game;var status=await Task.Run(()=>engine.Status(selectedGame));if(version!=refreshVersion)return;Installed=status;statusReady=true;
                UI<CheckBox>("HudSwitch").IsEnabled=status.HudCompatible;if(!status.HudCompatible)UI<CheckBox>("HudSwitch").IsChecked=false;
                if(!preserveSelection&&status.HudInstalled)UI<CheckBox>("ClickThroughSwitch").IsChecked=status.ClickThrough;
                Visible("Status",!status.HudCompatible);Text("Status",status.HudCompatible?"":L("Не подходит к этой версии игры"));
                string detected=Engine.GameSkin(game,false)??status.Skin??"dlc3";if(!preserveSelection&&skins.ContainsKey(detected))skins[detected].IsChecked=true;
                // Installed state is informational; never change the user's selected layout/theme here.
                if(!customizationChosen&&status.Customization!=null){customization=status.Customization.Clone();customizationChosen=true;}
                if(!preserveSelection){SetIconValues(status.Icons,status.IconSizes);SetTimers(status.Timers);UI<CheckBox>("IntroSwitch").IsChecked=status.SkipIntro;}
                MarkInGame(status);Text("GameReport",GameReport());
                if(initializing)return;
                ShowInstalledCursor(status);
                Text("HudNote",L(status.Layout==Layout?"Уже стоит. Переустановка ничего не сломает":"Оригиналы сохраняются, вернуть можно одной кнопкой"));
                Text("BackupState",L(status.HasBackup?"есть, файлы игры сохранены":"нет — пак сюда ещё не ставился"));Text("BackupPath",Path.Combine(game,Engine.BackupName));Text("NavBackupValue",status.HasBackup?L("Есть"):"");UI<Button>("RestoreBtn").IsEnabled=status.HasBackup&&!busy;
                string hardware=Engine.Settings(game,"settings_hardware.lua");string hardwareText=hardware==null?"":File.ReadAllText(hardware);var w=System.Text.RegularExpressions.Regex.Match(hardwareText,@"ViewWidth\s*=\s*(\d+)");var h=System.Text.RegularExpressions.Regex.Match(hardwareText,@"ViewHeight\s*=\s*(\d+)");
                int width,height;bool known=Int32.TryParse(w.Groups[1].Value,out width)&Int32.TryParse(h.Groups[1].Value,out height);
                if(hardware!=null&&System.Text.RegularExpressions.Regex.IsMatch(hardwareText,@"AutoResolution\s*=\s*true")){var bounds=System.Windows.Forms.Screen.PrimaryScreen.Bounds;width=bounds.Width;height=bounds.Height;known=true;}
                bool wide=known&&height>0&&Math.Abs(width/(double)height-16.0/9)<0.02;
                Text("ScreenText",known&&height>0?String.Format(L(wide?"{0}×{1} · 16:9, подходит":"{0}×{1} — не 16:9, ресурсы сместятся"),width,height):L("не удалось узнать — HUD рассчитан на 16:9"));
                UI<System.Windows.Shapes.Ellipse>("ScreenDot").Fill=new SolidColorBrush(!known?Color.FromRgb(199,199,204):wide?Color.FromRgb(52,199,89):Color.FromRgb(255,159,10));UpdateSkinNote();UpdateSummary();
            } catch(Exception e){if(version==refreshVersion){Visible("Status",true);Text("Status",e.Message);}}
        }
        async Task RunInstall(bool restore,Options options,string summary) {
            if(busy||!statusReady)return;
            appliedOnLastRun=false;lastPage=Page;busy=true;ShowPage("WorkPage");Visible("InstallBtn",false);Visible("RestoreBtn",false);Visible("DoneBtn",false);Visible("Bar",true);Visible("ErrorCircle",false);Visible("ErrorMark",false);
            UI<StackPanel>("Nav").IsEnabled=false;UI<Button>("ChangeFolder").IsEnabled=false;UI<RadioButton>("LangRu").IsEnabled=false;UI<RadioButton>("LangEn").IsEnabled=false;
            Text("Summary","");UI<StackPanel>("Loadout").Visibility=Visibility.Hidden;Visible("Status",false);ShowDock(false);
            UI<UIElement>("DoneCircle").BeginAnimation(UIElement.OpacityProperty,null);UI<UIElement>("DoneCircle").Opacity=0;UI<System.Windows.Shapes.Path>("DoneCheck").BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty,null);UI<System.Windows.Shapes.Path>("DoneCheck").StrokeDashOffset=11;
            Text("WorkTitle",L(restore?"Возвращаю оригинал…":"Устанавливаю…"));Text("WorkText",L("Сохраняю оригинальные файлы игры"));UI<Border>("BarFill").Width=0;
            // Progress<T> captures WPF's SynchronizationContext; file IO stays on a worker thread.
            var progress=new Progress<Tuple<int,int,string>>(p=>{Text("WorkText",p.Item3);Animate(UI<Border>("BarFill"),FrameworkElement.WidthProperty,400.0*p.Item1/p.Item2,90);});
            Action<int,int,string> report=(step,total,text)=>((IProgress<Tuple<int,int,string>>)progress).Report(Tuple.Create(step,total,text));
            try {
                var skipped=await Task.Run(()=>{if(restore)return engine.Restore(game,report);if(options.MenuBackground!=null&&options.BackgroundLogo)options.MenuBackground=BackgroundImage.AddLogo(options.MenuBackground,engine.Payload(@"backgrounds\forts-logo.png"));engine.Install(game,options,report);return new List<string>();});
                Visible("Bar",false);Text("WorkTitle",L("Готово"));
                string message=L(restore?"Файлы игры снова такие, какими были до установки.":"Готово. Запускай Forts.");if(skipped.Count>0)message+="\n"+L("Не тронул изменившиеся после установки: ")+String.Join(", ",skipped);
                Text("WorkText",message);Animate(UI<UIElement>("DoneCircle"),UIElement.OpacityProperty,1,180);Animate(UI<System.Windows.Shapes.Path>("DoneCheck"),System.Windows.Shapes.Shape.StrokeDashOffsetProperty,0,260);
                appliedOnLastRun=true;studio.Record(summary);
                applyProfile=false;
                if(options.RestoreBackground||restore)UI<CheckBox>("RestoreBackgroundSwitch").IsChecked=false;
                if(!restore){
                    string hint=SkinHint(options);
                    Text("WorkText",(summary.Length>225?summary.Substring(0,222)+"…":summary)+hint);
                    Visible("LaunchBtn",true);
                }
            } catch(Exception e){Visible("Bar",false);Visible("ErrorCircle",true);Visible("ErrorMark",true);Text("WorkTitle",L("Не получилось"));Text("WorkText",L(e.Message));}
            finally {busy=false;UI<RadioButton>("LangRu").IsEnabled=true;UI<RadioButton>("LangEn").IsEnabled=true;Visible("BackBtn",true);Visible("DoneBtn",true);ShowDock(true);UI<Button>("DoneBtn").Focus();}
        }
        void SavePreferences(string language=null) {if(preferences!=null)preferences.Save(new SavedPreferences{Language=language??lang,GamePath=game,Page=Page=="WorkPage"?lastPage:Page,Selection=Selection()});}
        void SwitchLanguage(string to) {if(busy)return;SavePreferences(to);var next=new WindowController(engine.PackRoot,game,to,noMotion,Selection(),preferences);next.PreferredPage=Page=="WorkPage"?lastPage:Page;next.updateDismissed=updateDismissed;
            next.acceptedSteps.UnionWith(acceptedSteps);next.baseline=baseline;next.preserveTracking=true;next.applyProfile=applyProfile;next.undo.AddRange(undo);
            next.Window.Width=Window.Width;next.Window.Height=Window.Height;next.Window.WindowState=Window.WindowState;
            replacingWindow=true;Application.Current.MainWindow=next.Window;next.Window.Show();Window.Close();}
        public void CompleteSelfUpdate(string file,Action<string> start=null){
            SavePreferences();
            if(start!=null)start(file);else SelfUpdate.Start(file);
            Window.Close();
        }
        static void OpenUrl(string url) {Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        // A newer release: the dot and the line on the Game section, plus a card over whatever is open.
        public void ShowUpdate(Version latest) {
            newVersion=latest;
            string title=String.Format(L("Доступна версия {0}"),latest);
            if(!downloadingUpdate)Visible("UpdateDownloadStatus",false);
            Text("ToastTitle",title);Visible("UpdateLink",true);Visible("CheckUpdateBtn",false);Visible("UpdateDot",true);
            Text("UpdateStatus",title);
            RefreshToast();
        }
        void RefreshToast() {
            bool show=newVersion!=null&&!updateDismissed&&Page!="WorkPage"&&Page!="BackupPage"&&!SheetView.OpenSheets(Window).Any();
            if(show==toastShown)return;toastShown=show;
            var toast=UI<LiquidGlass>("UpdateToast");var shift=toast.RenderTransform as TranslateTransform;
            if(shift==null||shift.IsFrozen)toast.RenderTransform=shift=new TranslateTransform();
            const double Away=360;
            if(noMotion){Motion.Set(shift,TranslateTransform.XProperty,0);toast.Visibility=show?Visibility.Visible:Visibility.Collapsed;return;}
            if(show){
                if(toast.Visibility!=Visibility.Visible){Motion.Set(shift,TranslateTransform.XProperty,Away);toast.Visibility=Visibility.Visible;}
                Motion.To(shift,TranslateTransform.XProperty,0,Springs.Slide);
            }else Motion.To(shift,TranslateTransform.XProperty,Away,Springs.Slide,()=>toast.Visibility=Visibility.Collapsed);
        }
        async void DownloadUpdate() {
            if(updateRepo==null||downloadingUpdate)return;downloadingUpdate=true;
            var link=UI<Button>("UpdateLink");var action=UI<Button>("ToastUpdate");var later=UI<Button>("ToastLater");
            var bar=UI<ProgressBar>("UpdateDownload");var toastBar=UI<ProgressBar>("ToastProgress");
            link.IsEnabled=false;action.IsEnabled=false;later.IsEnabled=false;
            bar.Value=0;bar.Visibility=Visibility.Visible;toastBar.Value=0;toastBar.Visibility=Visibility.Visible;
            Visible("UpdateDownloadStatus",true);Text("UpdateDownloadStatus",L("Скачиваю…"));Text("ToastNote",L("Скачиваю…"));
            try{
                string file=await Matchroom.Download(p=>Window.Dispatcher.BeginInvoke(new Action(()=>{bar.Value=p;toastBar.Value=p;})),null,updateRepo);
                CompleteSelfUpdate(file);
            }catch(Exception ex){
                Text("UpdateDownloadStatus",L(ex.Message));Text("ToastNote",L(ex.Message));
                link.IsEnabled=true;action.IsEnabled=true;later.IsEnabled=true;toastBar.Visibility=Visibility.Collapsed;
            }finally{downloadingUpdate=false;bar.Visibility=Visibility.Collapsed;}
        }
        async void CheckUpdates(bool manual=false) {
            if(checkingUpdates)return;checkingUpdates=true;
            UI<Button>("CheckUpdateBtn").IsEnabled=false;
            if(manual){Visible("UpdateProgress",true);Text("UpdateStatus",lang=="en"?"Checking…":"Проверяю…");}
            try {var data=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(engine.PackRoot,"app","version.json")));if(!data.ContainsKey("repo"))return;
                using(var http=new System.Net.Http.HttpClient{Timeout=TimeSpan.FromSeconds(8)}){http.DefaultRequestHeaders.UserAgent.ParseAdd("FortsSetup/"+data["version"]);string text=await http.GetStringAsync("https://api.github.com/repos/"+data["repo"]+"/releases/latest");var release=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(text);Version latest;string url=release["html_url"] as string;
                    if(!Version.TryParse(((string)release["tag_name"]).TrimStart('v'),out latest))throw new IOException("Invalid version");
                    if(latest>new Version(data["version"])&&url.StartsWith("https://github.com/",StringComparison.Ordinal)){updateRepo=data["repo"];ShowUpdate(latest);}
                    else {newVersion=null;RefreshToast();Visible("UpdateLink",false);Visible("CheckUpdateBtn",true);Visible("UpdateDot",false);if(manual)Text("UpdateStatus",(lang=="en"?"Up to date · ":"Установлена актуальная версия · ")+data["version"]);}
                }
            } catch(Exception e) {Trace.WriteLine("Update check: "+e.Message);if(manual)Text("UpdateStatus",lang=="en"?"Could not check. Try again later.":"Не удалось проверить. Повторите позже.");}
            finally {checkingUpdates=false;Visible("UpdateProgress",false);UI<Button>("CheckUpdateBtn").IsEnabled=true;}
        }
    }
}
