using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace FortsSetup {
    // Liquid Glass, as on the TahoeShell Dock: a floating shape that shows the content behind it blurred and
    // tinted, bends it inward along a convex bezel and catches light on its rim. The child is drawn crisp on top.
    //
    // WPF has no backdrop access, so the glass paints the element named by Source again through a VisualBrush.
    // Source must be the content BEHIND the glass and must not contain the glass itself.
    // Layers, bottom up: shadow and outline outside the shape; then, clipped to the shape, the blurred copy of
    // the source, the tint and a vector rim, all bent by the pixel shader (LiquidGlass.ShaderPath); the child.
    // Without the shader (no ps_3_0, software rendering, missing file) the same layers are shown unbent, with
    // the vector rim. The shader never samples that rim, so renderers that silently skip the effect
    // (RenderTargetBitmap does) still produce that picture.
    public class LiquidGlass : Decorator {
        const double ShadowBlur=24,ShadowOffset=6;
        const double RimStrength=0.9,RimWidth=1.25,RimBase=0.3,RimPower=1.6,InnerGlow=0.16;
        static string shaderPath;
        static PixelShader shader;
        static bool shaderTried,forceFallback;
        static event EventHandler Invalidated;
        static readonly Brush DefaultFill=Frozen(new SolidColorBrush(Color.FromRgb(0xF0,0xF0,0xF3)));
        static readonly Brush ShadowBrush=Frozen(new SolidColorBrush(Color.FromArgb(0x2B,0,0,0)));
        static readonly Pen OutlinePen=Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(0x12,0,0,0))),1));
        static readonly Pen RimPen=Frozen(new Pen(Frozen(new LinearGradientBrush(new GradientStopCollection{
            new GradientStop(Color.FromArgb(0xE0,255,255,255),0),new GradientStop(Color.FromArgb(0x55,255,255,255),0.32),
            new GradientStop(Color.FromArgb(0x38,255,255,255),0.5),new GradientStop(Color.FromArgb(0x55,255,255,255),0.68),
            new GradientStop(Color.FromArgb(0xB8,255,255,255),1)},new Point(0,0),new Point(1,1))),1));
        static T Frozen<T>(T value) where T:Freezable {value.Freeze();return value;}

        static LiquidGlass() {
            // Without a handler WPF throws when the render thread rejects bytecode; fall back instead.
            PixelShader.InvalidPixelShaderEncountered+=(s,e)=>{shader=null;shaderTried=true;Trace.WriteLine("LiquidGlass: the pixel shader was rejected");Invalidate();};
        }

        // Compiled liquidglass.ps (tools/compile_shaders.ps1). The app sets it before showing the window.
        public static string ShaderPath {
            get{return shaderPath;}
            set{if(shaderPath==value)return;shaderPath=value;shader=null;shaderTried=false;Invalidate();}
        }
        // Switches every glass to the fallback look; for tests and diagnostics.
        public static bool ForceFallback {
            get{return forceFallback;}
            set{if(forceFallback==value)return;forceFallback=value;Invalidate();}
        }
        static void Invalidate(){var handler=Invalidated;if(handler!=null)handler(null,EventArgs.Empty);}

        public static readonly DependencyProperty SourceProperty=Property("Source",typeof(FrameworkElement),null,null);
        public static readonly DependencyProperty RadiusProperty=Property("Radius",typeof(double),24.0,Length);
        public static readonly DependencyProperty TintProperty=Property("Tint",typeof(Color),Color.FromArgb(0x4F,0x99,0x99,0x99),null);
        public static readonly DependencyProperty BlurRadiusProperty=Property("BlurRadius",typeof(double),14.0,Length);
        public static readonly DependencyProperty RefractionProperty=Property("Refraction",typeof(double),40.0,Length);
        public static readonly DependencyProperty BezelProperty=Property("Bezel",typeof(double),19.0,Length);
        public static readonly DependencyProperty SaturationProperty=Property("Saturation",typeof(double),1.6,Length);
        public static readonly DependencyProperty FallbackFillProperty=Property("FallbackFill",typeof(Brush),DefaultFill,null);
        public static readonly DependencyProperty ShadowEnabledProperty=Property("ShadowEnabled",typeof(bool),true,null);
        public static readonly DependencyProperty ClarityProperty=Property("Clarity",typeof(double),0.0,Length);
        public static readonly DependencyProperty DispersionProperty=Property("Dispersion",typeof(double),0.0,Length);
        static DependencyProperty Property(string name,Type type,object initial,ValidateValueCallback valid) {
            return DependencyProperty.Register(name,type,typeof(LiquidGlass),new FrameworkPropertyMetadata(initial,(d,e)=>((LiquidGlass)d).Redraw()),valid);
        }
        static bool Length(object value){double v=(double)value;return v>=0&&!Double.IsInfinity(v);}

        // The content behind the glass.
        public FrameworkElement Source {get{return (FrameworkElement)GetValue(SourceProperty);}set{SetValue(SourceProperty,value);}}
        // Corner radius; half of the shorter side or more makes a capsule.
        public double Radius {get{return (double)GetValue(RadiusProperty);}set{SetValue(RadiusProperty,value);}}
        // Colour laid over the backdrop; its alpha is the amount.
        public Color Tint {get{return (Color)GetValue(TintProperty);}set{SetValue(TintProperty,value);}}
        // Radius of the backdrop blur, DIPs.
        public double BlurRadius {get{return (double)GetValue(BlurRadiusProperty);}set{SetValue(BlurRadiusProperty,value);}}
        // Largest inward shift of the lens (at the very edge), DIPs; limited to 60 % of the shorter side.
        public double Refraction {get{return (double)GetValue(RefractionProperty);}set{SetValue(RefractionProperty,value);}}
        // Width of the lens band along the edge, DIPs; limited to 30 % of the shorter side.
        public double Bezel {get{return (double)GetValue(BezelProperty);}set{SetValue(BezelProperty,value);}}
        public double Saturation {get{return (double)GetValue(SaturationProperty);}set{SetValue(SaturationProperty,value);}}
        // Opaque base under the backdrop: shows without a Source and where the Source is transparent.
        public Brush FallbackFill {get{return (Brush)GetValue(FallbackFillProperty);}set{SetValue(FallbackFillProperty,value);}}
        public bool ShadowEnabled {get{return (bool)GetValue(ShadowEnabledProperty);}set{SetValue(ShadowEnabledProperty,value);}}
        // Share of an almost sharp copy over the blur (0..1): lines stay faintly readable through the glass (the Mac Dock
        // uses 0.3). Off by default: it paints the Source a second time and roughly doubles the cost while it changes.
        public double Clarity {get{return (double)GetValue(ClarityProperty);}set{SetValue(ClarityProperty,value);}}
        // Chromatic dispersion in the lens, as a share of the shift (0.05 is already visible).
        public double Dispersion {get{return (double)GetValue(DispersionProperty);}set{SetValue(DispersionProperty,value);}}
        // True while the lens shader is in use (false: fallback look).
        public bool IsLensActive {get;private set;}

        // A drawing layer that never takes the mouse itself; the glass answers hit tests for its shape.
        sealed class Layer:DrawingVisual {
            protected override HitTestResult HitTestCore(PointHitTestParameters p){return null;}
            protected override GeometryHitTestResult HitTestCore(GeometryHitTestParameters p){return null;}
        }
        readonly ContainerVisual shadow=new ContainerVisual(),body=new ContainerVisual(),surface=new ContainerVisual(),backdrop=new ContainerVisual(),
            cachedShade=new ContainerVisual{CacheMode=new BitmapCache()}; // the static shadow blur is computed once, not on every frame
        readonly Layer shade=new Layer(),outline=new Layer(),blurred=new Layer(),sharp=new Layer(),overlay=new Layer();
        readonly BlurEffect backBlur=new BlurEffect(),clearBlur=new BlurEffect{Radius=3},shadeBlur=new BlurEffect{Radius=ShadowBlur};
        readonly List<Transform> watched=new List<Transform>();
        LensEffect lens;
        VisualBrush brush;
        Geometry shape;
        Size built;
        double pad;
        bool hooked;

        public LiquidGlass() {
            cachedShade.Children.Add(shade);shadow.Children.Add(cachedShade);shadow.Children.Add(outline);
            backdrop.Children.Add(blurred);backdrop.Children.Add(sharp);
            surface.Children.Add(backdrop);surface.Children.Add(overlay);
            body.Children.Add(surface);
            AddVisualChild(shadow);AddVisualChild(body);
            Loaded+=(s,e)=>{Hook();Redraw();Later();};
            Unloaded+=(s,e)=>Unhook();
            IsVisibleChanged+=(s,e)=>{if(IsVisible)Later();};
        }
        protected override int VisualChildrenCount {get{return Child==null?2:3;}}
        protected override Visual GetVisualChild(int index) {
            if(index==0)return shadow;
            if(index==1)return body;
            if(index==2&&Child!=null)return Child;
            throw new ArgumentOutOfRangeException("index");
        }
        protected override Size ArrangeOverride(Size size) {
            if(Child!=null)Child.Arrange(new Rect(size));
            if(size!=built){built=size;Redraw();Later();}
            if(!hooked&&PresentationSource.FromVisual(this)!=null)Hook();
            return size;
        }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) {
            return shape!=null&&shape.FillContains(p.HitPoint)?new PointHitTestResult(this,p.HitPoint):null;
        }

        // Re-reads where the glass is over its Source. Layout, scrolling and RenderTransform animations are followed
        // automatically; this is only for movement WPF reports in no other way.
        public void Refresh(){if(hooked)Watch();Sync();}

        // Offsets are final only after the whole layout pass.
        void Later(){Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(Refresh));}
        void Hook() {
            if(hooked)return;hooked=true;
            LayoutUpdated+=OnLayout;RenderCapability.TierChanged+=OnEnvironment;Invalidated+=OnEnvironment;
        }
        void Unhook() {
            if(!hooked)return;hooked=false;
            LayoutUpdated-=OnLayout;RenderCapability.TierChanged-=OnEnvironment;Invalidated-=OnEnvironment;
            Unwatch();
        }
        void OnEnvironment(object sender,EventArgs e){Redraw();}
        // LayoutUpdated is raised for any layout in the window: only compare, never invalidate (no layout loop).
        void OnLayout(object sender,EventArgs e){if(IsVisible){Watch();Sync();}}
        // RenderTransform animations raise no layout events, but the transforms themselves report every change.
        void OnMoved(object sender,EventArgs e){Sync();}
        void Watch() {
            var found=new List<Transform>();
            Collect(this,found);
            if(Source!=null)Collect(Source,found);
            bool same=found.Count==watched.Count;
            for(int i=0;same&&i<found.Count;i++)same=Object.ReferenceEquals(found[i],watched[i]);
            if(same)return;
            Unwatch();
            foreach(var transform in found){transform.Changed+=OnMoved;watched.Add(transform);}
        }
        void Unwatch() {
            foreach(var transform in watched)if(!transform.IsFrozen)transform.Changed-=OnMoved;
            watched.Clear();
        }
        static void Collect(DependencyObject node,List<Transform> found) {
            while(node!=null) {
                var element=node as UIElement;
                if(element!=null) {
                    var transform=element.RenderTransform;
                    if(transform!=null&&!transform.IsFrozen&&!found.Contains(transform))found.Add(transform);
                }
                node=VisualTreeHelper.GetParent(node);
            }
        }
        void Sync() {
            if(brush==null||!(built.Width>0&&built.Height>0))return;
            var source=brush.Visual;
            // A source that contains the glass would paint itself; leave the base fill then.
            if(source!=this&&!source.IsAncestorOf(this)) {
                // A VisualBrush addresses its visual in the coordinates of the visual's PARENT (offset and transforms included).
                var space=VisualTreeHelper.GetParent(source) as Visual??source;
                if(this.FindCommonVisualAncestor(space)!=null) {
                    Rect box=TransformToVisual(space).TransformBounds(new Rect(-pad,-pad,built.Width+2*pad,built.Height+2*pad));
                    if(!box.IsEmpty&&box.Width>0&&box.Height>0&&box.Width<1e6&&box.Height<1e6) {
                        Rect old=brush.Viewbox;
                        if(Math.Abs(old.X-box.X)>0.01||Math.Abs(old.Y-box.Y)>0.01||Math.Abs(old.Width-box.Width)>0.01||Math.Abs(old.Height-box.Height)>0.01)brush.Viewbox=box;
                        if(brush.Opacity!=1)brush.Opacity=1;
                        return;
                    }
                }
            }
            if(brush.Opacity!=0)brush.Opacity=0;
        }

        bool LensSupported() {
            if(forceFallback||RenderOptions.ProcessRenderMode==RenderMode.SoftwareOnly)return false;
            if((RenderCapability.Tier>>16)<2||!RenderCapability.IsPixelShaderVersionSupported(3,0))return false;
            var window=PresentationSource.FromVisual(this) as HwndSource;
            if(window!=null&&window.CompositionTarget!=null&&window.CompositionTarget.RenderMode==RenderMode.SoftwareOnly)return false;
            return LoadShader()!=null;
        }
        static PixelShader LoadShader() {
            if(shaderTried||String.IsNullOrEmpty(shaderPath))return shader;
            shaderTried=true;
            try {
                byte[] code=File.ReadAllBytes(shaderPath);
                // Version token ps_3_0 first, end token last: anything else would only fail later on the render thread.
                if(code.Length<12||code.Length%4!=0||BitConverter.ToUInt32(code,0)!=0xFFFF0300u||BitConverter.ToUInt32(code,code.Length-4)!=0x0000FFFFu)
                    throw new InvalidDataException("not ps_3_0 bytecode");
                var loaded=new PixelShader();loaded.SetStreamSource(new MemoryStream(code));loaded.Freeze();shader=loaded;
            } catch(Exception e) {Trace.WriteLine("LiquidGlass shader: "+e.Message);}
            return shader;
        }

        static Rect Grow(Rect r,double by){return new Rect(r.X-by,r.Y-by,Math.Max(0,r.Width+2*by),Math.Max(0,r.Height+2*by));}
        static void Clear(Layer layer){layer.RenderOpen().Close();}

        // Rebuilds the static drawing; the picture of the source stays live through the VisualBrush.
        void Redraw() {
            double w=built.Width,h=built.Height;
            if(!(w>0&&h>0)){shape=null;brush=null;Clear(shade);Clear(outline);Clear(blurred);Clear(sharp);Clear(overlay);surface.Effect=null;return;}
            double half=Math.Min(w,h)/2,radius=Math.Min(Radius,half),blur=BlurRadius;
            pad=Math.Ceiling(blur)+4; // keeps the fading border of the blur outside the shape
            var area=new Rect(0,0,w,h);var padded=Grow(area,pad);
            shape=Squircle.Geometry(area,radius);
            IsLensActive=LensSupported();

            var source=Source;
            if(source==null)brush=null;
            else if(brush==null||brush.Visual!=source)
                brush=new VisualBrush(source){ViewboxUnits=BrushMappingMode.Absolute,Stretch=Stretch.Fill,AutoLayoutContent=false,Opacity=0};
            using(var dc=blurred.RenderOpen()) {
                if(FallbackFill!=null)dc.DrawRectangle(FallbackFill,null,padded);
                if(brush!=null)dc.DrawRectangle(brush,null,padded);
            }
            backBlur.Radius=blur;
            blurred.Effect=blur>0&&brush!=null?backBlur:null;
            using(var dc=sharp.RenderOpen())if(brush!=null&&Clarity>0&&blur>0)dc.DrawRectangle(brush,null,padded);
            sharp.Opacity=Math.Min(1,Clarity);
            sharp.Effect=brush!=null&&Clarity>0&&blur>clearBlur.Radius?clearBlur:null;
            backdrop.Clip=new RectangleGeometry(padded); // the effect input is then exactly the padded rectangle

            using(var dc=overlay.RenderOpen()) {
                if(Tint.A>0)dc.DrawRectangle(Frozen(new SolidColorBrush(Tint)),null,padded);
                dc.DrawGeometry(null,RimPen,Squircle.Geometry(Grow(area,-0.5),Math.Max(0,radius-0.5)));
            }
            if(IsLensActive) {
                if(lens==null)lens=new LensEffect();
                lens.Use(shader);
                // The shader draws a superellipse that follows the continuous corner: 1.25 r with exponent 2.6,
                // fading to a circular arc where a capsule leaves no room for it.
                double smooth=Math.Max(0,Math.Min(1,(half/Math.Max(radius,0.01)-1)/0.6));
                double bezel=Math.Max(1,Math.Min(Bezel,half*0.6));
                lens.Surface=new Point4D(padded.Width,padded.Height,pad,0);
                lens.Shape=new Point4D(w/2,h/2,Math.Min(half,radius*(1+0.25*smooth)),2+0.6*smooth);
                lens.Lens=new Point4D(bezel,Math.Min(Refraction,half*1.2),Dispersion,Saturation);
                lens.Light=new Point4D(-0.70710678,-0.70710678,RimStrength,RimWidth);
                lens.Glow=new Point4D(RimBase,RimPower,InnerGlow,bezel*0.75);
                surface.Effect=lens;
            } else surface.Effect=null;
            // Clip is applied after the effect, so this also trims renderers that skip the shader.
            body.Clip=IsLensActive?Squircle.Geometry(Grow(area,0.5),radius+0.5):shape;

            var outside=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(Grow(area,ShadowBlur+ShadowOffset+4)),shape);
            outside.Freeze();shadow.Clip=outside;
            using(var dc=shade.RenderOpen())if(ShadowEnabled)dc.DrawGeometry(ShadowBrush,null,Squircle.Geometry(new Rect(0,ShadowOffset,w,h),radius));
            shade.Effect=ShadowEnabled?shadeBlur:null;
            using(var dc=outline.RenderOpen())dc.DrawGeometry(null,OutlinePen,Squircle.Geometry(Grow(area,0.5),radius+0.5));
            if(hooked)Watch(); // a new Source brings its own transforms
            Sync();
        }

        sealed class LensEffect:ShaderEffect {
            static readonly DependencyProperty InputProperty=RegisterPixelShaderSamplerProperty("Input",typeof(LensEffect),0,SamplingMode.Bilinear);
            static readonly DependencyProperty SurfaceProperty=Constant("Surface",0);
            static readonly DependencyProperty ShapeProperty=Constant("Shape",1);
            static readonly DependencyProperty LensProperty=Constant("Lens",2);
            static readonly DependencyProperty LightProperty=Constant("Light",3);
            static readonly DependencyProperty GlowProperty=Constant("Glow",4);
            static DependencyProperty Constant(string name,int register) {
                return DependencyProperty.Register(name,typeof(Point4D),typeof(LensEffect),new UIPropertyMetadata(new Point4D(),PixelShaderConstantCallback(register)));
            }
            public void Use(PixelShader value) {
                if(PixelShader==value)return;
                PixelShader=value;
                UpdateShaderValue(InputProperty);UpdateShaderValue(SurfaceProperty);UpdateShaderValue(ShapeProperty);
                UpdateShaderValue(LensProperty);UpdateShaderValue(LightProperty);UpdateShaderValue(GlowProperty);
            }
            public Point4D Surface {set{SetValue(SurfaceProperty,value);}}
            public Point4D Shape {set{SetValue(ShapeProperty,value);}}
            public Point4D Lens {set{SetValue(LensProperty,value);}}
            public Point4D Light {set{SetValue(LightProperty,value);}}
            public Point4D Glow {set{SetValue(GlowProperty,value);}}
        }
    }
}
