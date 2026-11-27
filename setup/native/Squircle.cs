using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FortsSetup {
    // A Border with Apple "continuous" corners: the curvature grows gradually into the corner instead of jumping
    // from a straight edge to a circle. The outline is the corner-smoothing construction (smoothing 0.6, which
    // matches UIKit's .continuous within a fraction of a point); when the radius leaves no room for the
    // transition (capsules, circles) it fades to a plain arc.
    public class Squircle : Decorator {
        const double Smoothing=0.6;
        public static readonly DependencyProperty BackgroundProperty=DependencyProperty.Register("Background",typeof(Brush),typeof(Squircle),
            new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender|FrameworkPropertyMetadataOptions.SubPropertiesDoNotAffectRender));
        public static readonly DependencyProperty BorderBrushProperty=DependencyProperty.Register("BorderBrush",typeof(Brush),typeof(Squircle),
            new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender|FrameworkPropertyMetadataOptions.SubPropertiesDoNotAffectRender));
        public static readonly DependencyProperty BorderThicknessProperty=DependencyProperty.Register("BorderThickness",typeof(double),typeof(Squircle),
            new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsMeasure|FrameworkPropertyMetadataOptions.AffectsRender),Valid);
        public static readonly DependencyProperty RadiusProperty=DependencyProperty.Register("Radius",typeof(double),typeof(Squircle),
            new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsArrange|FrameworkPropertyMetadataOptions.AffectsRender),Valid);
        public static readonly DependencyProperty ClipChildProperty=DependencyProperty.Register("ClipChild",typeof(bool),typeof(Squircle),
            new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.AffectsArrange));
        public static readonly DependencyProperty PaddingProperty=DependencyProperty.Register("Padding",typeof(Thickness),typeof(Squircle),
            new FrameworkPropertyMetadata(new Thickness(),FrameworkPropertyMetadataOptions.AffectsMeasure|FrameworkPropertyMetadataOptions.AffectsRender));
        static bool Valid(object value){double v=(double)value;return v>=0&&!Double.IsInfinity(v);}

        public Brush Background {get{return (Brush)GetValue(BackgroundProperty);}set{SetValue(BackgroundProperty,value);}}
        public Brush BorderBrush {get{return (Brush)GetValue(BorderBrushProperty);}set{SetValue(BorderBrushProperty,value);}}
        public double BorderThickness {get{return (double)GetValue(BorderThicknessProperty);}set{SetValue(BorderThicknessProperty,value);}}
        public double Radius {get{return (double)GetValue(RadiusProperty);}set{SetValue(RadiusProperty,value);}}
        public bool ClipChild {get{return (bool)GetValue(ClipChildProperty);}set{SetValue(ClipChildProperty,value);}}
        public Thickness Padding {get{return (Thickness)GetValue(PaddingProperty);}set{SetValue(PaddingProperty,value);}}

        // The child lives in its own container (as in Viewbox), so ClipChild never touches the child's Clip.
        readonly ContainerVisual host=new ContainerVisual();
        UIElement child;
        public Squircle(){AddVisualChild(host);}
        public override UIElement Child {
            get{return child;}
            set{
                if(child==value)return;
                if(child!=null){host.Children.Remove(child);RemoveLogicalChild(child);}
                child=value;
                if(value!=null){AddLogicalChild(value);host.Children.Add(value);}
                InvalidateMeasure();
            }
        }
        // Report the child to the logical tree too: theme resources (DynamicResource) travel down it, and the
        // base Decorator only knows about its own field, not ours.
        protected override System.Collections.IEnumerator LogicalChildren {
            get{return (child==null?new UIElement[0]:new[]{child}).GetEnumerator();}
        }
        protected override int VisualChildrenCount {get{return 1;}}
        protected override Visual GetVisualChild(int index){if(index!=0)throw new ArgumentOutOfRangeException("index");return host;}

        Thickness Inset(){double b=BorderThickness;var p=Padding;return new Thickness(b+p.Left,b+p.Top,b+p.Right,b+p.Bottom);}
        protected override Size MeasureOverride(Size constraint) {
            var i=Inset();double w=i.Left+i.Right,h=i.Top+i.Bottom;
            if(child==null)return new Size(Math.Max(0,w),Math.Max(0,h));
            child.Measure(new Size(Math.Max(0,constraint.Width-w),Math.Max(0,constraint.Height-h)));
            return new Size(Math.Max(0,child.DesiredSize.Width+w),Math.Max(0,child.DesiredSize.Height+h));
        }
        protected override Size ArrangeOverride(Size size) {
            var i=Inset();
            if(child!=null)child.Arrange(new Rect(i.Left,i.Top,Math.Max(0,size.Width-i.Left-i.Right),Math.Max(0,size.Height-i.Top-i.Bottom)));
            double b=BorderThickness;
            host.Clip=ClipChild?Geometry(Deflate(new Rect(size),b),Math.Max(0,Radius-b)):null;
            return size;
        }
        protected override void OnRender(DrawingContext dc) {
            var outer=new Rect(RenderSize);if(outer.Width<=0||outer.Height<=0)return;
            double b=BorderThickness;
            if(Background!=null)dc.DrawGeometry(Background,null,Geometry(outer,Radius));
            if(BorderBrush!=null&&b>0){
                // The stroke runs along the middle of the border, so it stays inside the outline.
                var pen=new Pen(BorderBrush,b);
                dc.DrawGeometry(null,pen,Geometry(Deflate(outer,b/2),Math.Max(0,Radius-b/2)));
            }
        }
        static Rect Deflate(Rect r,double by){return new Rect(r.X+by,r.Y+by,Math.Max(0,r.Width-2*by),Math.Max(0,r.Height-2*by));}

        // Frozen outline of a rectangle with continuous corners; radius is limited to half of the shorter side.
        public static System.Windows.Media.Geometry Geometry(Rect rect,double radius) {
            if(rect.IsEmpty||!(rect.Width>0)||!(rect.Height>0))return System.Windows.Media.Geometry.Empty;
            double budget=Math.Min(rect.Width,rect.Height)/2;
            radius=Math.Min(radius,budget);
            if(!(radius>0.01)){var plain=new RectangleGeometry(rect);plain.Freeze();return plain;}

            // One corner, in its own frame: u runs along the incoming edge, v turns into the shape.
            double smoothing=Math.Max(0,Math.Min(Smoothing,budget/radius-1));
            double p=Math.Min((1+smoothing)*radius,budget);
            double arcAngle=90*(1-smoothing);
            double arc=Math.Sin(Radians(arcAngle/2))*radius*Math.Sqrt(2);
            double toControl=radius*Math.Tan(Radians((90-arcAngle)/4));
            double c=toControl*Math.Cos(Radians(45*smoothing)),d=c*Math.Tan(Radians(45*smoothing));
            double b=Math.Max(0,(p-arc-c-d)/3),a=2*b;

            var geometry=new StreamGeometry();
            using(var g=geometry.Open()) {
                var corners=new[]{rect.TopRight,rect.BottomRight,rect.BottomLeft,rect.TopLeft};
                var along=new[]{new Vector(1,0),new Vector(0,1),new Vector(-1,0),new Vector(0,-1)};
                for(int i=0;i<4;i++) {
                    Vector u=along[i],v=along[(i+1)%4];
                    Point start=corners[i]-u*p;
                    if(i==0)g.BeginFigure(start,true,true);else g.LineTo(start,true,true);
                    Point first=start+u*(a+b+c)+v*d;
                    g.BezierTo(start+u*a,start+u*(a+b),first,true,true);
                    Point second=first+u*arc+v*arc;
                    g.ArcTo(second,new Size(radius,radius),0,false,SweepDirection.Clockwise,true,true);
                    g.BezierTo(second+u*d+v*c,second+u*d+v*(b+c),second+u*d+v*(a+b+c),true,true);
                }
            }
            geometry.Freeze();return geometry;
        }
        static double Radians(double degrees){return degrees*Math.PI/180;}
    }
}
