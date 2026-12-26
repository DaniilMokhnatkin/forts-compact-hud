using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using Microsoft.Win32;

namespace FortsSetup {
    // Composited preview. Positions are in a fixed 960 x 540 scene; animated
    // parts reuse the shipped art. The game is the authoritative renderer.
    internal sealed class LiveHud : Canvas {
        readonly Canvas strip=new Canvas(),resources=new Canvas(),modes=new Canvas();
        readonly Border left=new Border(),right=new Border(),tabs=new Border();
        readonly string layout,assets;
        readonly BitmapSource stripImage;
        readonly Image cards=new Image();
        readonly bool en;
        bool first=true;
        static T Add<T>(Canvas parent,T item,double x,double y) where T:FrameworkElement {
            SetLeft(item,x);SetTop(item,y);parent.Children.Add(item);return item;
        }
        BitmapSource Art(string file){return WindowController.Bitmap(Path.Combine(assets,file));}
        static CroppedBitmap Cut(BitmapSource b,int x,int y,int w,int h){
            var part=new CroppedBitmap(b,new Int32Rect(x,y,w,h));part.Freeze();return part;
        }
        static Image Pic(ImageSource source,double w,double h){return new Image{Source=source,Width=w,Height=h,Stretch=Stretch.Fill};}
        static TextBlock Value(string text,int w){return new TextBlock{Width=w,Text=text,FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,TextAlignment=TextAlignment.Center};}
        public LiveHud(string path,string key,bool english,bool detail=false){
            layout=key;assets=path;en=english;Width=960;Height=detail?266:540;ClipToBounds=true;
            var bg=Art(Directory.GetFiles(Path.Combine(assets,"gallery","tactical")).OrderBy(p=>p).First());
            var field=Cut(bg,0,0,bg.PixelWidth*5/8,bg.PixelHeight*5/8);
            Background=new ImageBrush(field){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Bottom};
            stripImage=Art("hud_after.png");
            Add(this,strip,0,Height-180);
            foreach(var frame in new[]{left,right}){frame.Width=156;frame.Height=120;frame.CornerRadius=new CornerRadius(8);frame.BorderThickness=new Thickness(2);}
            Add(strip,left,5,55);Add(strip,right,799,55);
            var commander=Pic(Cut(stripImage,0,35,135,107),135,107);
            commander.Clip=Geometry.Parse("M0,19 H30 L25,13 L30,12 L44,17 V4 H79 L80,28 L88,36 L80,38 L84,56 L71,65 L72,84 H134 V107 H0 Z");
            Add(strip,commander,9,64);
            cards.Source=Cut(stripImage,375,61,214,51);cards.Stretch=Stretch.Fill;Add(strip,cards,373,90);
            tabs.Width=464;tabs.Height=26;tabs.CornerRadius=new CornerRadius(5);
            Add(strip,tabs,248,148);
            if(key=="compact")tabs.Child=Pic(Cut(stripImage,248,115,464,25),464,25);
            else if(key=="zors"||key=="grib"){
                bool z=key=="zors";var photo=Art(Directory.GetFiles(Path.Combine(assets,"gallery",key)).OrderBy(p=>p).ElementAt(z?2:0));
                var source=new TransformedBitmap(photo,new ScaleTransform(960.0/photo.PixelWidth,540.0/photo.PixelHeight));
                tabs.Width=560;SetLeft(tabs,200);
                var row=new Canvas{Width=560,Height=24};
                for(int i=0;i<5;i++){
                    var tab=Pic(Cut(source,202+112*i,510,108,24),108,24);
                    tab.Clip=new RectangleGeometry(new Rect(0,1,108,22),11,11);
                    Add(row,tab,112*i+2,0);
                }
                tabs.Child=row;
                commander.Source=Cut(source,0,434,148,100);commander.Width=148;commander.Height=100;
                commander.Clip=Geometry.Parse("M0,79 V44 Q0,14 28,17 L57,20 L65,12 L81,0 H99 L120,26 L107,35 L116,71 L105,80 H148 V100 H0 Z");
                SetLeft(commander,9);SetTop(commander,74);
            }else{
                tabs.Child=new TextBlock{Text=en?"Materials        Devices        Technology        Weapons        Ammo":"Материалы       Устройства       Технология       Оружие       Боеприпасы",FontSize=12,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.White};
            }
            Add(strip,modes,814,148);Add(strip,resources,358,54);
            for(int i=0;i<5;i++){
                var button=new Border{Width=22,Height=22,CornerRadius=new CornerRadius(4),Child=Value(new[]{"#","∥","×","Ⅱ","≡"}[i],22)};
                Add(modes,button,i*27,0);
            }
        }
        void Place(FrameworkElement el,double x,double y){
            double oldX=GetLeft(el),oldY=GetTop(el);SetLeft(el,x);SetTop(el,y);
            if(first||Motion.Reduced)return;
            var t=el.RenderTransform as TranslateTransform;
            if(t==null||t.IsFrozen){t=new TranslateTransform();el.RenderTransform=t;}
            Motion.From(t,TranslateTransform.XProperty,oldX+t.X-x,0,Springs.Page);
            Motion.From(t,TranslateTransform.YProperty,oldY+t.Y-y,0,Springs.Page);
        }
        public void Update(HudCustomization value){
            var v=value.For(layout);bool corner=v.Resources=="corner";
            double scale=v.Cards/80.0,drop=v.Tabs?0:30;
            Color color=CustomizationDialog.Hue((230+v.Hue+360)%360);
            if(layout=="zors")color=Color.FromRgb(96,48,140);
            if(layout=="grib")color=Color.FromRgb(115,43,31);
            if(v.White)color=Color.FromRgb(47,48,55);
            var brush=new SolidColorBrush(color);
            foreach(var p in new[]{left,right}){p.Background=brush;p.BorderBrush=Brushes.LightGray;p.Opacity=v.Background/100.0;}
            tabs.Visibility=v.Tabs?Visibility.Visible:Visibility.Collapsed;tabs.Background=layout=="tactical"?brush:Brushes.Transparent;
            cards.Width=214*scale;cards.Height=51*scale;Place(cards,480-cards.Width/2,143+drop-cards.Height);
            for(int i=0;i<modes.Children.Count;i++){
                var button=(Border)modes.Children[i];button.Visibility=i<3&&!v.Indicators?Visibility.Collapsed:Visibility.Visible;
                button.Background=v.White?Brushes.White:brush;((TextBlock)button.Child).Foreground=v.White?Brushes.Black:Brushes.White;
            }
            resources.Children.Clear();
            if(corner&&(layout=="grib"||layout=="zors")){
                Add(resources,Pic(Art(layout+"_resource_corner.png"),152,69),0,0);
                Add(resources,Value("600 / 600",108),35,18);Add(resources,Value("3000 / 3000",108),35,43);
            }else{
                for(int i=0;i<2;i++){
                    var readout=new Border{Background=layout=="compact"?Sheet.Colour("#ED0A0C17"):brush,CornerRadius=new CornerRadius(6),Width=118,Height=28};
                    var n=Value(i==0?"70  /  600":"634  /  3000",118);n.VerticalAlignment=VerticalAlignment.Center;readout.Child=n;
                    Add(resources,readout,corner?0:124*i,corner?32*i:0);
                }
            }
            Place(resources,corner?(layout=="grib"||layout=="zors"?800:815):359,corner?71:106+drop-cards.Height);
            first=false;
        }
    }

    public sealed partial class WindowController {
        bool comparing,liveBefore;
        UIElement beforeComparison;
        Brush photoBefore;
        internal void ShowLive(){
            if(!Engine.CanCustomize(Layout))return;
            var host=UI<Viewbox>("LiveHost");var canvas=new LiveHud(assets,Layout,lang=="en");canvas.Update(customization);
            host.Child=canvas;Visible("LiveHost",true);Visible("ShotCaptionBox",true);
            Text("ShotCaption",T("Предпросмотр · удерживай пробел для сравнения","Preview · hold Space to compare"));
            UI<Button>("LiveBtn").Content=T("Галерея","Gallery");Text("PhotoCount","●");Animate(host,UIElement.OpacityProperty,1,160);
        }
        void CompareHud(bool before){
            if(before==comparing)return;
            var host=UI<Viewbox>("LiveHost");var photo=UI<Border>("HudShot");
            if(before){
                liveBefore=host.Visibility==Visibility.Visible;beforeComparison=host.Child;photoBefore=photo.Background;
                string key=Installed!=null&&Installed.HudInstalled?Installed.Layout:Layout;
                if(Engine.CanCustomize(key)){
                    var canvas=new LiveHud(assets,key,lang=="en");canvas.Update(Installed!=null&&Installed.HudInstalled&&Installed.Customization!=null?Installed.Customization:new HudCustomization{Background=key=="tactical"?100:0});host.Child=canvas;Visible("LiveHost",true);
                }else{Visible("LiveHost",false);photo.Background=new ImageBrush(Bitmap(Directory.GetFiles(Path.Combine(assets,"gallery",key)).OrderBy(p=>p).First()));}
                Text("CompareText",(Installed!=null&&Installed.HudInstalled?T("В игре · ","In game · "):T("Исходный вариант · ","Default · "))+L(layoutNames[key]));
            }else{
                host.Child=beforeComparison;Visible("LiveHost",liveBefore);photo.Background=photoBefore;beforeComparison=null;
            }
            Visible("CompareBadge",before);comparing=before;
        }
        string Appearance(string xaml){
            light=studio.State.Theme=="light";
            if(studio.State.Theme=="auto")try{light=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",0))!=0;}catch{}
            if(!light)return xaml;
            string[] old={"#ECECEF","#B6B6C2","#9696A2","#FF6961","#32D74B","#1C1C21","#2A2A2E","#161618","#0AFFFFFF","#0DFFFFFF","#12FFFFFF","#1CFFFFFF","#26FFFFFF","#17FFFFFF","#1FFFFFFF","#40FFFFFF","#66FFFFFF","#151621","#0E0E10","#33000000","#10FFFFFF"};
            string[] fresh={"#1E2029","#555963","#636672","#A62F35","#167443","#FBFBFD","#FFFFFF","#F3F4F7","#0D101423","#0D101423","#100F1428","#19101528","#22101528","#20101528","#23101528","#48101528","#60101528","#FFFFFF","#DFE2EA","#0C000000","#14000000"};
            for(int i=0;i<old.Length;i++)xaml=xaml.Replace(old[i],fresh[i]);
            return xaml;
        }
    }
}
