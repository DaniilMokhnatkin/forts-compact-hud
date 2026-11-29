using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace FortsSetup {
    // The motion rules of the design system. Everything springs (Motion); nothing uses ad-hoc timings.
    public static class Springs {
        public static readonly SpringParams Select=new SpringParams(0.34,0.82);   // selection pills
        public static readonly SpringParams Page=new SpringParams(0.34,0.92);     // page content settling in
        public static readonly SpringParams Slide=new SpringParams(0.42,0.80);    // sheets and the action bar sliding out
        public static readonly SpringParams Reveal=new SpringParams(0.38,1.00);   // sections opening
    }

    // The selection indicator of a segmented control or of the sidebar: a sibling of the choices
    // that springs to whichever one is checked.
    public static class SelectionPill {
        public static void Attach(Panel choices,FrameworkElement pill,bool vertical) {
            Action<bool> place=animate=>Place(choices,pill,vertical,animate);
            foreach(var radio in choices.Children.OfType<RadioButton>())
                radio.Checked+=(s,e)=>choices.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>place(true)));
            choices.SizeChanged+=(s,e)=>place(false);
            choices.Loaded+=(s,e)=>place(false);
        }
        public static void Place(Panel choices,FrameworkElement pill,bool vertical,bool animate) {
            var chosen=choices.Children.OfType<RadioButton>().FirstOrDefault(r=>r.IsChecked==true);
            if(chosen==null){pill.Visibility=Visibility.Hidden;return;}
            if(chosen.ActualWidth<=0||!chosen.IsDescendantOf(choices))return;
            var origin=chosen.TranslatePoint(new Point(),choices);
            var shift=Shift(pill);if(shift==null)return;
            bool first=pill.Visibility!=Visibility.Visible||(!vertical&&pill.Width<=0);
            pill.Visibility=Visibility.Visible;
            var axis=vertical?TranslateTransform.YProperty:TranslateTransform.XProperty;
            double to=vertical?origin.Y:origin.X;
            if(!animate||first){Motion.Set(shift,axis,to);if(!vertical)Motion.Set(pill,FrameworkElement.WidthProperty,chosen.ActualWidth);return;}
            Motion.To(shift,axis,to,Springs.Select);
            if(!vertical)Motion.To(pill,FrameworkElement.WidthProperty,chosen.ActualWidth,Springs.Select);
        }
        static TranslateTransform Shift(FrameworkElement element) {
            var direct=element.RenderTransform as TranslateTransform;if(direct!=null){
                // XAML resources can hand out frozen transforms; animate a private copy.
                if(direct.IsFrozen){direct=direct.Clone();element.RenderTransform=direct;}
                return direct;
            }
            var group=element.RenderTransform as TransformGroup;return group==null?null:group.Children.OfType<TranslateTransform>().FirstOrDefault();
        }
    }

    // Marks the choice that is installed in the game right now (a check badge on its tile).
    public static class InGame {
        public static readonly DependencyProperty IsProperty=DependencyProperty.RegisterAttached("Is",typeof(bool),typeof(InGame),new PropertyMetadata(false));
        public static bool GetIs(DependencyObject element){return (bool)element.GetValue(IsProperty);}
        public static void SetIs(DependencyObject element,bool value){element.SetValue(IsProperty,value);}
    }

    // Slides a section open or closed instead of letting it pop in.
    public static class Reveal {
        static readonly DependencyProperty WantedProperty=DependencyProperty.RegisterAttached("Wanted",typeof(bool?),typeof(Reveal));
        public static void Set(FrameworkElement element,bool show,bool animate) {
            var wanted=(bool?)element.GetValue(WantedProperty);
            if(wanted==show&&animate)return;
            element.SetValue(WantedProperty,(bool?)show);
            if(!animate||Motion.Reduced||!element.IsDescendantOfLoadedWindow()||!((FrameworkElement)element.Parent).IsVisible){
                Motion.Set(element,FrameworkElement.MaxHeightProperty,double.PositiveInfinity);
                Motion.Set(element,UIElement.OpacityProperty,1);
                element.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                return;
            }
            if(show){
                bool fresh=element.Visibility!=Visibility.Visible;
                double from=fresh?0:Shown(element);
                element.Visibility=Visibility.Visible;
                Motion.Set(element,FrameworkElement.MaxHeightProperty,double.PositiveInfinity);
                element.InvalidateMeasure();element.UpdateLayout();
                double height=Math.Max(0,element.DesiredSize.Height-element.Margin.Top-element.Margin.Bottom);
                // reopening a section that is still closing continues from where it is
                Motion.Set(element,FrameworkElement.MaxHeightProperty,from);
                if(fresh)Motion.Set(element,UIElement.OpacityProperty,0);
                Motion.To(element,FrameworkElement.MaxHeightProperty,height,Springs.Reveal,()=>Motion.Set(element,FrameworkElement.MaxHeightProperty,double.PositiveInfinity));
                Motion.To(element,UIElement.OpacityProperty,1,Springs.Reveal);
            }else{
                if(element.Visibility!=Visibility.Visible){element.Visibility=Visibility.Collapsed;return;}
                Motion.Set(element,FrameworkElement.MaxHeightProperty,Shown(element));
                Motion.To(element,UIElement.OpacityProperty,0,Springs.Reveal);
                Motion.To(element,FrameworkElement.MaxHeightProperty,0,Springs.Reveal,()=>{element.Visibility=Visibility.Collapsed;Motion.Set(element,FrameworkElement.MaxHeightProperty,double.PositiveInfinity);Motion.Set(element,UIElement.OpacityProperty,1);});
            }
        }
        static double Shown(FrameworkElement element) {return Math.Max(0,Math.Min(element.ActualHeight,element.MaxHeight));}
        static bool IsDescendantOfLoadedWindow(this FrameworkElement element) {
            var window=Window.GetWindow(element);return window!=null&&window.IsLoaded&&element.Parent is FrameworkElement;
        }
    }
}
