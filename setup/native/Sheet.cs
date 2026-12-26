using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace FortsSetup {
    // Shared pieces of sheets: the same group box, hairline and caption as the main window.
    public static class Sheet {
        public static Brush Res(Window owner,string key){return (Brush)owner.FindResource(key);}
        public static Style Style(Window owner,string key){return (Style)owner.FindResource(key);}
        public static Brush Colour(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFrom(hex);b.Freeze();return b;}
        public static Squircle Group(Window owner,UIElement child,Thickness padding){return new Squircle{Radius=10,Background=Res(owner,"Group"),Padding=padding,Child=child};}
        public static Border Separator(Window owner){return new Border{Height=1,Background=Res(owner,"Separator"),VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Stretch};}
        public static TextBlock Caption(Window owner,string text,Thickness margin){return new TextBlock{Text=text,Foreground=Res(owner,"SecondaryText"),FontSize=12,FontWeight=FontWeights.Medium,Margin=margin};}
    }

    // A sheet inside the main window, as on macOS: the window dims and a glass panel drops from the top.
    // ShowDialog() keeps the modal contract the callers rely on (it returns when the sheet closes).
    public class SheetView : ContentControl {
        public string Title {get;private set;}
        public Button CloseButton {get;private set;}
        public Window OwnerWindow {get;private set;}
        public bool IsOpen {get;private set;}
        public event CancelEventHandler Closing;
        public event EventHandler Closed;
        Grid root,host;
        Border veil;
        FrameworkElement card;
        DispatcherFrame frame;
        bool? result;
        IInputElement returnFocus;
        // Raised with the owner window whenever a sheet opens or has closed.
        public static event Action<Window> OpenChanged;
        static void Changed(Window owner){var handler=OpenChanged;if(handler!=null)handler(owner);}

        protected SheetView(Window owner) {
            OwnerWindow=owner;Focusable=false;
            KeyDown+=(s,e)=>{if(e.Key==Key.Escape&&CloseButton!=null&&CloseButton.IsEnabled){e.Handled=true;Close();}};
        }
        public bool? DialogResult {get{return result;}set{result=value;Close();}}

        // Title, subtitle and a round close button; returns the body grid the sheet fills.
        protected Grid Layout(string title,string subtitle,string closeName) {
            Title=title;AutomationProperties.SetName(this,title);
            root=new Grid();root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
            Content=root;
            var heading=new StackPanel{Margin=new Thickness(28,24,64,0)};
            heading.Children.Add(new TextBlock{Text=title,FontFamily=(FontFamily)OwnerWindow.FindResource("Display"),FontSize=20,FontWeight=FontWeights.Bold,TextWrapping=TextWrapping.Wrap});
            if(!String.IsNullOrEmpty(subtitle))heading.Children.Add(new TextBlock{Text=subtitle,Foreground=Sheet.Res(OwnerWindow,"SecondaryText"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,7,0,0)});
            root.Children.Add(heading);
            var body=new Grid{Margin=new Thickness(28,18,28,26)};Grid.SetRow(body,1);root.Children.Add(body);
            CloseButton=new Button{Style=Sheet.Style(OwnerWindow,"IconButton"),Content=Geometry.Parse("M4.5,4.5 L11.5,11.5 M11.5,4.5 L4.5,11.5"),
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,16,16,0),ToolTip=closeName};
            AutomationProperties.SetName(CloseButton,closeName);Grid.SetRowSpan(CloseButton,2);root.Children.Add(CloseButton);
            CloseButton.Click+=(s,e)=>Close();
            return body;
        }

        public static IEnumerable<SheetView> OpenSheets(Window owner) {
            var layer=owner.FindName("SheetLayer") as Grid;
            if(layer==null)return Enumerable.Empty<SheetView>();
            return layer.Children.OfType<FrameworkElement>().Select(e=>e.Tag as SheetView).Where(v=>v!=null&&v.IsOpen).ToArray();
        }

        public void Show() {
            if(IsOpen)return;
            var layer=(Grid)OwnerWindow.FindName("SheetLayer");var behind=(FrameworkElement)OwnerWindow.FindName("Backdrop");
            IsOpen=true;result=null;returnFocus=Keyboard.FocusedElement;
            // A short window scrolls the sheet instead of cutting it off.
            double room=Math.Max(320,(layer.ActualHeight>0?layer.ActualHeight:OwnerWindow.ActualHeight/((Grid)OwnerWindow.FindName("Shell")).LayoutTransform.Value.M22)-56);
            if(!Double.IsNaN(Height)&&Height>room){
                root.Height=Height;Content=null;Content=new ScrollViewer{Style=Sheet.Style(OwnerWindow,"InnerScroll"),Content=root};Height=room;
            }else MaxHeight=room;
            veil=new Border{Background=Sheet.Colour("#8C000000"),CornerRadius=new CornerRadius(8)};
            bool light=((SolidColorBrush)OwnerWindow.FindResource("Label")).Color.R<100;
            Foreground=Sheet.Res(OwnerWindow,"Label");
            var glass=new LiquidGlass{Source=behind,Radius=21,Tint=light?Color.FromArgb(242,249,249,252):Color.FromArgb(239,36,36,41),FallbackFill=Sheet.Res(OwnerWindow,"Elevated"),BlurRadius=40,Refraction=12,Bezel=14,Saturation=1.4,ShadowEnabled=true};
            glass.Child=this;
            card=new Grid{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(24,24,24,24)};
            ((Grid)card).Children.Add(glass);
            var scale=new ScaleTransform(1,1);var shift=new TranslateTransform();
            var transforms=new TransformGroup();transforms.Children.Add(scale);transforms.Children.Add(shift);
            card.RenderTransformOrigin=new Point(0.5,0);card.RenderTransform=transforms;
            host=new Grid{Tag=this};host.Children.Add(veil);host.Children.Add(card);
            KeyboardNavigation.SetTabNavigation(host,KeyboardNavigationMode.Cycle);
            layer.Visibility=Visibility.Visible;layer.Children.Add(host);
            Block(true);Changed(OwnerWindow);
            Motion.From(veil,UIElement.OpacityProperty,0,1,Springs.Slide);
            Motion.From(card,UIElement.OpacityProperty,0,1,Springs.Page);
            Motion.From(shift,TranslateTransform.YProperty,-44,0,Springs.Slide);
            Motion.From(scale,ScaleTransform.ScaleXProperty,0.95,1,Springs.Slide);
            Motion.From(scale,ScaleTransform.ScaleYProperty,0.95,1,Springs.Slide);
            Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{if(IsOpen&&!IsKeyboardFocusWithin)MoveFocus(new TraversalRequest(FocusNavigationDirection.First));}));
        }

        public bool? ShowDialog() {
            Show();
            var running=new DispatcherFrame();frame=running;
            EventHandler ownerClosed=(s,e)=>running.Continue=false;
            OwnerWindow.Closed+=ownerClosed;
            try{Dispatcher.PushFrame(running);}finally{OwnerWindow.Closed-=ownerClosed;frame=null;}
            return result;
        }

        public void Close() {
            if(!IsOpen)return;
            if(Closing!=null){var args=new CancelEventArgs();Closing(this,args);if(args.Cancel){result=null;return;}}
            IsOpen=false;
            var layer=(Grid)OwnerWindow.FindName("SheetLayer");var closing=host;
            closing.IsHitTestVisible=false;
            Block(OpenSheets(OwnerWindow).Any());
            // back to where the keyboard was before the sheet
            var back=returnFocus as UIElement;if(back!=null&&back.IsVisible)back.Focus();
            Changed(OwnerWindow);
            Action remove=()=>{layer.Children.Remove(closing);if(layer.Children.Count==0)layer.Visibility=Visibility.Collapsed;};
            var quick=new SpringParams(0.24,1.0);
            Motion.To(veil,UIElement.OpacityProperty,0,quick);
            var shift=((TransformGroup)card.RenderTransform).Children.OfType<TranslateTransform>().First();
            Motion.To(shift,TranslateTransform.YProperty,-22,quick);
            Motion.To(card,UIElement.OpacityProperty,0,quick,remove);
            if(frame!=null)frame.Continue=false;
            if(Closed!=null)Closed(this,EventArgs.Empty);
        }

        // While a sheet is up the window behind it takes neither the keyboard nor the Enter key.
        void Block(bool blocked) {
            var app=(UIElement)OwnerWindow.FindName("AppLayer");
            app.PreviewGotKeyboardFocus-=KeepOut;
            if(blocked)app.PreviewGotKeyboardFocus+=KeepOut;
            foreach(string name in new[]{"InstallBtn","RestoreBtn","DoneBtn"}){
                var button=OwnerWindow.FindName(name) as Button;if(button==null)continue;
                if(blocked){if(button.IsDefault){button.Tag="default";button.IsDefault=false;}}
                else if("default".Equals(button.Tag)){button.Tag=null;button.IsDefault=true;}
            }
        }
        static void KeepOut(object sender,KeyboardFocusChangedEventArgs e){e.Handled=true;}
    }
}
