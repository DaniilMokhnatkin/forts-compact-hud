using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Media;

namespace FortsSetup {
    // Full-screen viewer, like Quick Look: the picture on black, controls on floating glass.
    public sealed class GalleryViewer : Window {
        public int Index {get;private set;}
        public readonly Image Picture=new Image{Stretch=Stretch.Uniform,Margin=new Thickness(24,24,24,96)};
        public readonly TextBlock Counter=new TextBlock{FontWeight=FontWeights.SemiBold,FontSize=13,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,MinWidth=64,TextAlignment=TextAlignment.Center};
        readonly TextBlock caption=new TextBlock{VerticalAlignment=VerticalAlignment.Center,FontSize=12,Foreground=Sheet.Colour("#D9FFFFFF"),Margin=new Thickness(12,0,12,0),MaxWidth=360,TextTrimming=TextTrimming.CharacterEllipsis};
        readonly string[] files;
        readonly bool noMotion;
        int revision;
        public GalleryViewer(Window owner,string[] paths,int index,string theme,bool english,bool reduced){
            Owner=owner;files=(string[])paths.Clone();Index=index;noMotion=reduced;Title=(english?"Screenshots — ":"Скриншоты — ")+theme;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;WindowState=WindowState.Maximized;ShowInTaskbar=false;
            Background=Sheet.Colour("#101013");FontFamily=owner.FontFamily;FontSize=13;UseLayoutRounding=true;Resources.MergedDictionaries.Add(owner.Resources);
            var root=new Grid();Content=root;
            var well=new Grid{Background=Sheet.Colour("#101013")};well.Children.Add(Picture);root.Children.Add(well);
            root.Children.Add(new TextBlock{Text=Title,Foreground=Brushes.White,FontSize=13,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,6,0,0),Opacity=0.8});
            var close=new Button{Style=(Style)owner.FindResource("Secondary"),Foreground=Brushes.White,Background=Sheet.Colour("#33FFFFFF"),Content=english?"Close · Esc":"Закрыть · Esc",HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,2,12,0)};
            AutomationProperties.SetAutomationId(close,"GalleryClose");close.Click+=(s,e)=>Close();
            var closeBack=new Border{CornerRadius=new CornerRadius(16),Background=Sheet.Colour("#40FFFFFF"),Height=32,Width=0,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=close.Margin};
            close.SizeChanged+=(s,e)=>closeBack.Width=close.ActualWidth;
            root.Children.Add(closeBack);root.Children.Add(close);
            var bar=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(8,0,8,0),VerticalAlignment=VerticalAlignment.Center};
            var previous=Arrow(owner,"IconChevronLeft",english?"Previous":"Назад","GalleryPrevious",-1);bar.Children.Add(previous);bar.Children.Add(Counter);
            bar.Children.Add(Arrow(owner,"IconChevronRight",english?"Next":"Далее","GalleryNext",1));bar.Children.Add(caption);
            bar.Children.Add(new TextBlock{Text=english?"← → to browse":"← → для переключения",VerticalAlignment=VerticalAlignment.Center,Foreground=Sheet.Colour("#8CFFFFFF"),FontSize=11,Margin=new Thickness(0,0,10,0)});
            var glass=new LiquidGlass{Source=well,Radius=26,Height=52,Tint=Color.FromArgb(110,70,70,78),BlurRadius=24,Refraction=12,Bezel=14,Saturation=1.5,ShadowEnabled=true,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,22)};
            glass.Child=bar;root.Children.Add(glass);
            KeyDown+=(s,e)=>{if(e.Key==Key.Escape)Close();else if(e.Key==Key.Left){Step(-1);e.Handled=true;}else if(e.Key==Key.Right){Step(1);e.Handled=true;}};
            Loaded+=(s,e)=>{Motion.From(root,UIElement.OpacityProperty,0,1,Springs.Page);var shift=new TranslateTransform();glass.RenderTransform=shift;Motion.From(shift,TranslateTransform.YProperty,70,0,Springs.Slide);};
            Load();
        }
        Button Arrow(Window owner,string icon,string name,string id,int delta){
            var button=new Button{Style=(Style)owner.FindResource("IconButton"),Content=owner.FindResource(icon),Foreground=Brushes.White,Width=32,Height=32,IsEnabled=files.Length>1,ToolTip=name};
            AutomationProperties.SetName(button,name);AutomationProperties.SetAutomationId(button,id);button.Click+=(s,e)=>Step(delta);return button;
        }
        public void Step(int delta){if(files.Length==0)return;Index=(Index+delta+files.Length)%files.Length;Load();}
        async void Load(){if(files.Length==0)return;int token=++revision;string file=files[Index];Counter.Text=(Index+1)+" / "+files.Length;caption.Text=System.Text.RegularExpressions.Regex.Replace(Path.GetFileNameWithoutExtension(file),@"^\d+\s*","");try{
            var bitmap=await Task.Run(()=>WindowController.Bitmap(file));if(token!=revision)return;Picture.Source=bitmap;
            if(noMotion)Motion.Set(Picture,UIElement.OpacityProperty,1);else Motion.From(Picture,UIElement.OpacityProperty,0.35,1,Springs.Page);
        }catch(Exception e){caption.Text=e.Message;}}
    }
}
