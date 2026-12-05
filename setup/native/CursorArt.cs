using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace FortsSetup {
    public enum CursorRole { Pointer, Link, Pan }
    public sealed class CursorImage { public BitmapSource Bitmap; public Point Hotspot; /* in bitmap pixels */ }
    public sealed class CursorSetInfo { public string Id; public string Title; public bool Tintable; public string DefaultColor; }

    // Stock cursor artwork (vectors), import of user cursors and composition of the game's 64x64 textures.
    // The artwork anchors follow the game's cursor offsets and the beam sprite's sampled area.
    // Rendering uses WPF visuals: call from an STA thread. Returned bitmaps are frozen, straight-alpha BGRA32.
    public static class CursorArt {
        public const int TextureSize=64;
        // The beam's mouse_pan sprite samples the top-left 0.625 × 0.625 of the texture.
        const int PanSpriteSize=40;
        public static Point ArtworkAnchor(CursorRole role){
            return role==CursorRole.Pan?new Point(PanSpriteSize/2,PanSpriteSize/2):GameHotspot(role);
        }
        public static readonly CursorRole[] Roles={CursorRole.Pointer,CursorRole.Link,CursorRole.Pan};
        public static string FileName(CursorRole r){return r==CursorRole.Link?"mouse_link.dds":r==CursorRole.Pan?"mouse_pan.dds":"mouse_normal.dds";}
        public static Point GameHotspot(CursorRole r){return r==CursorRole.Link?new Point(16,0):new Point(0,0);}
        public static readonly CursorSetInfo[] Sets={
            new CursorSetInfo{Id="tahoe",Title="macOS Tahoe",Tintable=true,DefaultColor="black"},
            new CursorSetInfo{Id="classic",Title="Классика",Tintable=true,DefaultColor="white"},
            new CursorSetInfo{Id="bold",Title="Контрастный",Tintable=true,DefaultColor="yellow"},
            new CursorSetInfo{Id="neon",Title="Неон",Tintable=true,DefaultColor="cyan"},
            new CursorSetInfo{Id="crystal",Title="Стекло",Tintable=true,DefaultColor="cyan"},
            new CursorSetInfo{Id="pixel",Title="Пиксели",Tintable=true,DefaultColor="white"},
            new CursorSetInfo{Id="mushroom",Title="Мухомор",Tintable=false,DefaultColor="red"}};
        public static readonly Dictionary<string,string> Colors=new Dictionary<string,string>{
            {"black","1C1C1E"},{"white","FFFFFF"},{"blue","0A84FF"},{"purple","BF5AF2"},{"pink","FF375F"},
            {"red","FF453A"},{"orange","FF9F0A"},{"yellow","FFD60A"},{"green","30D158"},{"cyan","64D2FF"}};

        const int MaxFileBytes=4*1024*1024, MaxDimension=1024;

        // ---------------------------------------------------------------- stock artwork

        public static BitmapSource RenderStock(string setId,CursorRole role,string colorId,int sizePercent){
            CheckPercent(sizePercent);
            return RenderSet(setId,role,colorId,sizePercent/100.0,TextureSize);
        }
        public static BitmapSource RenderPreview(string setId,CursorRole role,string colorId,double pixelSize){
            if(!(pixelSize>=8&&pixelSize<=1024))throw new ArgumentException("Недопустимый размер превью курсора.");
            return RenderSet(setId,role,colorId,1,(int)Math.Round(pixelSize));
        }
        public static BitmapSource RenderGameDefault(CursorRole role){
            // Plain white with a heavy black outline, sized like the stock textures.
            var look=new Look{Outline=Rgb("000000"),Detail=Rgb("000000"),Edge=role==CursorRole.Pointer?3.1:3.4,DetailWidth=1.1,
                Height=role==CursorRole.Pointer?61:role==CursorRole.Link?41:32,Fills=new Brush[]{Solid(Rgb("FFFFFF"))}};
            Shape shape=role==CursorRole.Pointer?GameArrow:role==CursorRole.Link?PointingHand:OpenHand;
            return RenderVector(shape,look,role,1,TextureSize,null);
        }

        static BitmapSource RenderSet(string setId,CursorRole role,string colorId,double scale,int size){
            var info=Sets.FirstOrDefault(i=>i.Id==setId);
            if(info==null)throw new ArgumentException("Неизвестный набор курсоров.");
            string key=!info.Tintable||String.IsNullOrEmpty(colorId)?info.DefaultColor:colorId;
            if(!Colors.ContainsKey(key))throw new ArgumentException("Неизвестный цвет курсора.");
            Color color=Rgb(Colors[key]);
            if(setId=="pixel")return RenderPixel(role,color,scale,size);
            if(setId=="mushroom")return RenderMushroom(role,scale,size);
            bool light=IsLight(color);
            Color contrast=Rgb(light?"1C1C1E":"FFFFFF");
            Shape shape=role==CursorRole.Link?PointingHand:role==CursorRole.Pan?OpenHand:setId=="classic"?SharpArrow:setId=="bold"?BoldArrow:RoundArrow;
            var look=new Look{Height=role==CursorRole.Pointer?59:role==CursorRole.Link?43:34,Outline=contrast,Detail=contrast};
            Action<DrawingContext,Geometry[],double> extra=null;
            switch(setId){
                case "tahoe":
                    look.Fills=new Brush[]{Vertical(Mix(color,Rgb("FFFFFF"),light?0.0:0.13),Mix(color,Rgb("000000"),light?0.07:0.12))};
                    look.Edge=2.9;look.DetailWidth=1.6;
                    look.Shadow=Color.FromArgb(105,0,0,0);look.ShadowX=0.8;look.ShadowY=2;look.ShadowBlur=1.6;
                    break;
                case "classic":
                    look.Outline=look.Detail=Rgb(light?"000000":"FFFFFF");
                    look.Fills=new Brush[]{Solid(color)};look.Edge=2.3;look.DetailWidth=1.5;
                    look.Shadow=Color.FromArgb(64,0,0,0);look.ShadowX=2;look.ShadowY=2;look.ShadowBlur=0.6;
                    break;
                case "bold":
                    look.Outline=look.Detail=Rgb(light?"000000":"FFFFFF");
                    look.Fills=new Brush[]{Solid(color)};look.Edge=3.7;look.Ring=1.5;look.RingColor=Rgb(light?"FFFFFF":"000000");look.DetailWidth=2.3;
                    look.Height=role==CursorRole.Pointer?61:role==CursorRole.Link?45:37;
                    look.Shadow=Color.FromArgb(80,0,0,0);look.ShadowX=1;look.ShadowY=1.5;look.ShadowBlur=1;
                    break;
                case "neon": {
                    // A very dark colour cannot glow: use a white tube with a dark halo instead.
                    bool dark=Luma(color)<0.2;
                    Color tube=dark?Rgb("F2F2F7"):color;
                    look.Outline=tube;look.Detail=Mix(tube,Rgb("FFFFFF"),0.2);
                    look.Fills=new Brush[]{Vertical(Mix(Rgb("17171F"),color,0.16),Rgb("0B0B10"))};
                    look.Edge=2.8;look.DetailWidth=1.4;look.Core=Mix(tube,Rgb("FFFFFF"),0.72);
                    look.Height=role==CursorRole.Pointer?57:role==CursorRole.Link?42:33;
                    look.Glow=dark?Color.FromArgb(215,0,0,0):Color.FromArgb(235,color.R,color.G,color.B);look.GlowBlur=2;look.GlowGain=1.5;
                    break;
                }
                case "crystal": {
                    byte top=(byte)(light?150:176),bottom=(byte)(light?228:236);
                    look.Fills=new Brush[]{Diagonal(Alpha(Mix(color,Rgb("FFFFFF"),light?0.45:0.3),top),Alpha(color,bottom))};
                    look.Outline=light?Color.FromArgb(215,18,28,44):Color.FromArgb(235,255,255,255);
                    look.Detail=light?Color.FromArgb(150,18,28,44):Color.FromArgb(170,255,255,255);
                    look.Edge=1.8;look.DetailWidth=1.2;look.Translucent=true;
                    look.Ring=0.9;look.RingColor=light?Color.FromArgb(120,255,255,255):Color.FromArgb(110,0,0,0);
                    look.Shadow=Color.FromArgb(115,0,0,0);look.ShadowX=0.8;look.ShadowY=2.2;look.ShadowBlur=1.8;
                    extra=Specular;
                    break;
                }
            }
            return RenderVector(shape,look,role,scale,size,extra);
        }

        sealed class Shape {
            public string[] Parts;   // closed outlines, back to front
            public string Details;   // open lines (finger separators)
            public Point Tip, SideA, SideB; // pointer only: the click tip and a point along each side of it
            public double FingerX;   // link only: centre of the pointing finger
        }
        sealed class Look {
            public Brush[] Fills;
            public Color Outline, Detail, RingColor, Shadow, Glow;
            public Color? Core;
            public double Edge, Ring, DetailWidth, Height, ShadowX, ShadowY, ShadowBlur, GlowBlur, GlowGain;
            public bool Translucent;
        }

        // Path data uses arbitrary units; Layout scales it to the wanted height around the click point.
        static readonly Shape RoundArrow=new Shape{
            Parts=new[]{"M 0,0 L 0,43 C 0,46.4 2.2,47.2 4.5,45 L 11.2,38.6 L 16.8,51.2 C 17.7,53.3 19.4,53.9 21.5,53 L 24.8,51.5 C 26.8,50.6 27.5,48.8 26.6,46.8 L 21,34.4 L 30,34.4 C 33.3,34.4 34.3,32.1 32,30 Z"},
            Tip=new Point(0,0),SideA=new Point(0,43),SideB=new Point(32,30)};
        static readonly Shape SharpArrow=new Shape{
            Parts=new[]{"M 0,0 L 0,46.2 L 10.9,36.1 L 18.5,53.2 L 26.3,49.8 L 19,33 L 33,33 Z"},
            Tip=new Point(0,0),SideA=new Point(0,46.2),SideB=new Point(33,33)};
        static readonly Shape BoldArrow=new Shape{
            Parts=new[]{"M 0,0 L 0,42 C 0,45.4 2.2,46.2 4.6,44.2 L 10.8,38.8 L 15.8,50 C 16.8,52.2 18.8,52.8 21,52 L 27,49.5 C 29.4,48.4 30,46.4 29,44.2 L 23.8,33.4 L 32.4,33.4 C 36,33.4 37,30.6 34.4,28.4 Z"},
            Tip=new Point(0,0),SideA=new Point(0,42),SideB=new Point(34.4,28.4)};
        static readonly Shape GameArrow=new Shape{
            Parts=new[]{"M 0,0 L 11.5,44 L 17,39.5 L 23.5,55 L 33,47 L 25.5,35.5 L 31,32 Z"},
            Tip=new Point(0,0),SideA=new Point(11.5,44),SideB=new Point(31,32)};

        const string PointingPath="M -4.4,4.4 C -4.4,2 -2.4,0 0,0 C 2.4,0 4.4,2 4.4,4.4 L 4.4,15.4 C 4.8,13.8 6.2,12.7 7.9,12.7 C 9.7,12.7 11,13.9 11.3,15.5 "+
            "C 11.8,14.6 12.9,14 14.4,14.1 C 16.2,14.2 17.5,15.5 17.7,17.1 C 18.3,16.3 19.2,16 20.4,16.1 C 22.4,16.3 23.7,17.9 23.7,19.9 "+
            "L 23.7,26.5 C 23.7,30.4 22.4,32.4 21.2,34.4 C 20.6,35.4 20.3,36.4 20.3,37.5 C 20.3,39 19.3,40 17.8,40 L 3.8,40 C 2.6,40 1.8,39.4 1.4,38.4 "+
            "C 0,35.2 -2.4,32.8 -5,30.2 L -10.2,24.6 C -11.9,22.8 -12,20.6 -10.5,19.3 C -9,18 -7,18.4 -5.6,20 L -4.4,21.4 Z";
        static readonly Shape PointingHand=new Shape{Parts=new[]{PointingPath},Details="M 4.4,15 L 4.4,24.5 M 11.3,15.8 L 11.3,24.5 M 17.7,17.4 L 17.7,24.8",FingerX=0};

        const string OpenPath="M 8,5 C 8,3.2 9.4,1.9 11.1,1.9 C 12.6,1.9 13.8,2.8 14.2,4.1 L 14.2,2.5 C 14.2,0.6 15.6,-0.8 17.4,-0.8 C 19.2,-0.8 20.6,0.6 20.6,2.5 "+
            "C 21,1.5 22.2,0.8 23.7,0.9 C 25.4,1 26.8,2.3 26.8,4.1 L 26.8,8.4 C 27.2,6.8 28.2,5.8 29.7,5.8 C 31.4,5.8 32.7,7.2 32.7,9 "+
            "L 32.7,19 C 32.7,23 31.2,25 29.8,27 C 29,28.1 28.7,29.2 28.7,30.4 C 28.7,31.4 28,32 27,32 L 14.4,32 C 13.4,32 12.6,31.6 12.1,30.7 "+
            "C 10.4,27.8 7,25.6 4,22.4 L -0.4,17 C -1.8,15.2 -1.5,13 0.2,12 C 1.8,11 3.8,11.6 5.2,13.2 L 8,16.4 Z";
        static readonly Shape OpenHand=new Shape{Parts=new[]{OpenPath},Details="M 14.2,4 L 14.2,16 M 20.6,2.8 L 20.6,16 M 26.8,7.4 L 26.8,17"};

        static readonly Shape MushroomArrow=new Shape{
            Parts=new[]{
                "M 13,28 L 27,22 C 28,32 31,39 35.5,45 C 39.5,51 36,56 29.5,56.6 C 23,57.2 19.6,53 20.8,48 C 21.2,41 18,34 13,28 Z",
                "M 0,0 C 14,0.6 32,7.5 39,19 C 42,24.2 39,28.2 34,27 C 25,25 15,29.5 10.5,37 C 8,41.4 2.4,41.6 1,37 C 0,32 0,14 0,0 Z"},
            Tip=new Point(0,0),SideA=new Point(0,14),SideB=new Point(14,0.6)};
        static readonly Shape MushroomPointing=new Shape{
            Parts=new[]{PointingPath,"M 2,35.5 L 20,35.5 C 22,35.5 23,36.5 23,38.5 L 23,42.5 C 23,44.5 22,45.5 20,45.5 L 2,45.5 C 0,45.5 -1,44.5 -1,42.5 L -1,38.5 C -1,36.5 0,35.5 2,35.5 Z"},
            Details="M 4.4,15 L 4.4,24.5 M 11.3,15.8 L 11.3,24.5 M 17.7,17.4 L 17.7,24.8",FingerX=0};
        static readonly Shape MushroomOpen=new Shape{
            Parts=new[]{OpenPath,"M 12.5,28 L 28.5,28 C 30.5,28 31.5,29 31.5,31 L 31.5,34 C 31.5,36 30.5,37 28.5,37 L 12.5,37 C 10.5,37 9.5,36 9.5,34 L 9.5,31 C 9.5,29 10.5,28 12.5,28 Z"},
            Details=OpenHand.Details};

        static BitmapSource RenderMushroom(CursorRole role,double scale,int size){
            bool pointer=role==CursorRole.Pointer;
            Shape shape=pointer?MushroomArrow:role==CursorRole.Link?MushroomPointing:MushroomOpen;
            Brush cap=Diagonal(Rgb("FF5148"),Rgb("B30F18")), cream=Diagonal(Rgb("FFF8E8"),Rgb("EBD6AE"));
            var look=new Look{Outline=Rgb("3B1410"),Detail=Rgb("3B1410"),Edge=2.4,DetailWidth=1.5,
                Height=pointer?60:role==CursorRole.Link?45:36,Shadow=Color.FromArgb(95,0,0,0),ShadowX=1,ShadowY=2,ShadowBlur=1.4,
                Fills=new[]{cream,cap}};
            // x, y, radius of the white warts, in path units
            double[][] dots=pointer?new[]{new[]{7.6,9.5,3.3},new[]{21.0,12.5,4.0},new[]{32.0,21.0,2.7},new[]{5.4,24.5,2.9},new[]{15.6,22.8,2.3},new[]{5.8,34.8,1.8}}
                :role==CursorRole.Link?new[]{new[]{3.4,40.0,2.2},new[]{11.0,41.0,2.7},new[]{18.6,40.0,2.2}}
                :new[]{new[]{14.0,32.0,2.2},new[]{20.5,33.0,2.7},new[]{27.0,32.0,2.2}};
            Action<DrawingContext,Geometry[],double> warts=(dc,parts,unit)=>{
                // The transform of the cap carries path units to pixels.
                Matrix m=parts[1].Transform.Value;
                dc.PushClip(parts[1]);
                foreach(var d in dots){
                    Point c=m.Transform(new Point(d[0],d[1]));double r=d[2]*m.M11;
                    dc.DrawEllipse(Solid(Color.FromArgb(90,90,0,0)),null,new Point(c.X+0.5*unit,c.Y+0.8*unit),r,r);
                    dc.DrawEllipse(Solid(Rgb("FFFDF5")),null,c,r,r);
                }
                dc.Pop();
            };
            return RenderVector(shape,look,role,scale,size,warts);
        }

        // Bright rim inside the glass plus a soft gloss near the top.
        static void Specular(DrawingContext dc,Geometry[] parts,double unit){
            foreach(var g in parts){
                Rect b=g.Bounds;
                var rim=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
                rim.GradientStops.Add(new GradientStop(Color.FromArgb(255,255,255,255),0));
                rim.GradientStops.Add(new GradientStop(Color.FromArgb(120,255,255,255),0.45));
                rim.GradientStops.Add(new GradientStop(Color.FromArgb(40,255,255,255),0.65));
                rim.GradientStops.Add(new GradientStop(Color.FromArgb(220,255,255,255),1));
                var gloss=new RadialGradientBrush(Color.FromArgb(150,255,255,255),Color.FromArgb(0,255,255,255));
                dc.PushClip(g);
                dc.DrawEllipse(gloss,null,new Point(b.Left+b.Width*0.3,b.Top+b.Height*0.34),b.Width*0.34,b.Height*0.24);
                dc.DrawGeometry(null,new Pen(rim,3.4*unit){LineJoin=PenLineJoin.Round},g);
                dc.Pop();
            }
        }

        // Places the path so that the outer edge of the outline touches the game's click point.
        static Geometry[] Layout(Shape shape,Look look,CursorRole role,double scale,double preview,out Geometry details){
            Geometry[] raw=shape.Parts.Select(p=>Geometry.Parse(p)).ToArray();
            Rect box=raw[0].Bounds;foreach(var g in raw)box.Union(g.Bounds);
            // The faint halo of translucent glass does not count: its solid outline marks the click point.
            double edge=look.Edge+(look.Translucent?0:look.Ring),k;Vector offset;
            if(role==CursorRole.Pointer){
                Vector a=shape.SideA-shape.Tip,b=shape.SideB-shape.Tip;a.Normalize();b.Normalize();
                Vector inward=a+b;inward.Normalize();
                double half=Math.Acos(Math.Max(-1,Math.Min(1,a*b)))/2;
                Vector miter=inward*(edge/Math.Sin(half)); // from the outline's outer tip to the path tip
                k=(look.Height-miter.Y-edge)/(box.Bottom-shape.Tip.Y);
                offset=miter-k*(Vector)shape.Tip;
            }else{
                k=(look.Height-2*edge)/box.Height;
                if(role==CursorRole.Link){
                    k=Math.Min(k,(GameHotspot(role).X-edge)/(shape.FingerX-box.Left));
                    offset=new Vector(-k*shape.FingerX,edge-k*box.Top);
                }else offset=new Vector(-k*(box.Left+box.Width/2),-k*(box.Top+box.Height/2));
            }
            Point hot=ArtworkAnchor(role);
            var matrix=new Matrix(k*scale*preview,0,0,k*scale*preview,preview*(hot.X+scale*offset.X),preview*(hot.Y+scale*offset.Y));
            Func<string,Geometry> place=data=>{var g=Geometry.Parse(data).Clone();g.Transform=new MatrixTransform(matrix);return g;};
            details=shape.Details==null?null:place(shape.Details);
            return shape.Parts.Select(place).ToArray();
        }

        static BitmapSource RenderVector(Shape shape,Look look,CursorRole role,double scale,int size,Action<DrawingContext,Geometry[],double> extra){
            double preview=size/(double)TextureSize,unit=scale*preview;
            Geometry details;Geometry[] parts=Layout(shape,look,role,scale,preview,out details);
            // Pointers keep a sharp miter at the click tip; hands are rounded.
            PenLineJoin join=role==CursorRole.Pointer?PenLineJoin.Miter:PenLineJoin.Round;
            Func<Color,double,Pen> pen=(c,w)=>new Pen(Solid(c),w*unit){LineJoin=join,MiterLimit=10,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            Brush black=Solid(Rgb("000000"));
            // Translucent glass must not show the inner half of its own strokes.
            Func<Geometry,Geometry> outside=g=>Geometry.Combine(new RectangleGeometry(new Rect(0,0,size,size)),g,GeometryCombineMode.Exclude,null,0.01,ToleranceType.Absolute);
            byte[] art=Draw(size,dc=>{
                if(look.Ring>0)foreach(var g in parts){
                    if(look.Translucent)dc.PushClip(outside(g));
                    dc.DrawGeometry(null,pen(look.RingColor,2*(look.Edge+look.Ring)),g);
                    if(look.Translucent)dc.Pop();
                }
                for(int i=0;i<parts.Length;i++){
                    if(look.Translucent)dc.PushClip(outside(parts[i]));
                    dc.DrawGeometry(null,pen(look.Outline,2*look.Edge),parts[i]);
                    if(look.Translucent)dc.Pop();
                    if(look.Core.HasValue)dc.DrawGeometry(null,pen(look.Core.Value,look.Edge*0.95),parts[i]);
                    dc.DrawGeometry(look.Fills[i],null,parts[i]);
                }
                if(details!=null){
                    // finger lines stay inside the hand, off its outline
                    dc.PushClip(parts[0]);dc.DrawGeometry(null,pen(look.Detail,look.DetailWidth),details);dc.Pop();
                }
                if(extra!=null)extra(dc,parts,unit);
            });
            byte[] mask=look.Shadow.A==0&&look.Glow.A==0?null:Draw(size,dc=>{foreach(var g in parts)dc.DrawGeometry(black,pen(Rgb("000000"),2*(look.Edge+look.Ring)),g);});
            if(look.Glow.A>0)Underlay(art,mask,size,look.Glow,0,0,Math.Max(1,(int)Math.Round(look.GlowBlur*unit)),look.GlowGain);
            if(look.Shadow.A>0)Underlay(art,mask,size,look.Shadow,(int)Math.Round(look.ShadowX*unit),(int)Math.Round(look.ShadowY*unit),(int)Math.Round(look.ShadowBlur*unit),1);
            return FromPremultiplied(art,size,size);
        }

        static byte[] Draw(int size,Action<DrawingContext> paint){
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())paint(dc);
            var target=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);target.Render(visual);
            var pixels=new byte[size*size*4];target.CopyPixels(pixels,size*4,0);return pixels;
        }

        // Adds a blurred, shifted copy of the silhouette behind premultiplied art (drop shadow or glow).
        static void Underlay(byte[] art,byte[] mask,int size,Color color,int dx,int dy,int radius,double gain){
            var alpha=new float[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                int sx=x-dx,sy=y-dy;
                if(sx>=0&&sy>=0&&sx<size&&sy<size)alpha[y*size+x]=mask[(sy*size+sx)*4+3]/255f;
            }
            if(radius>0)for(int pass=0;pass<3;pass++){Blur(alpha,size,radius,true);Blur(alpha,size,radius,false);}
            for(int i=0;i<alpha.Length;i++){
                int p=i*4;
                // Nothing is added inside the silhouette, so glass stays clear and edges composite as usual.
                double a=Math.Min(1,alpha[i]*gain)*(color.A/255.0)*(1-mask[p+3]/255.0);
                if(a<=0)continue;
                art[p]=Clamp(art[p]+color.B*a);art[p+1]=Clamp(art[p+1]+color.G*a);art[p+2]=Clamp(art[p+2]+color.R*a);art[p+3]=Clamp(art[p+3]+255*a);
            }
        }
        static void Blur(float[] data,int size,int radius,bool horizontal){
            var line=new float[size];int step=horizontal?1:size;float norm=1f/(2*radius+1);
            for(int n=0;n<size;n++){
                int start=horizontal?n*size:n;float sum=0;
                for(int i=-radius;i<=radius;i++)if(i>=0&&i<size)sum+=data[start+i*step];
                for(int i=0;i<size;i++){
                    line[i]=sum*norm;
                    if(i+radius+1<size)sum+=data[start+(i+radius+1)*step];
                    if(i-radius>=0)sum-=data[start+(i-radius)*step];
                }
                for(int i=0;i<size;i++)data[start+i*step]=line[i];
            }
        }

        // ---------------------------------------------------------------- pixel art

        // X outline, o fill; blocks are 3 texture pixels at 100%.
        static readonly string[] PixelArrow={
            "X...........","XX..........","XoX.........","XooX........","XoooX.......","XooooX......","XoooooX.....",
            "XooooooX....","XoooooooX...","XooooooooX..","XoooooooooX.","XooooooXXXXX","XoooXooX....","XooXXooX....",
            "XoX..XooX...","XX...XooX...","X.....XooX..","......XooX..",".......XX..."};
        // The pointing finger is centred on the boundary after column 4 (15 px from the left).
        static readonly string[] PixelHand={
            "....XX........","...XooX.......","...XooX.......","...XooXXX.....","...XooXooXXX..","...XooXooXooX.",
            "XX.XooXooXooXX","XoXXoooooooooX","XooXoooooooooX",".XoooooooooooX","..XooooooooooX","..XoooooooooX.",
            "...XooooooooX.","...XXXXXXXXXX."};
        static readonly string[] PixelPan={
            "......XX......","...XXXooXXX...","..XooXooXooX..","..XooXooXooXXX","..XooXooXooXoX","..XooXooXooXoX",
            "XXXooooooooooX","XooXoooooooooX",".XoooooooooooX","..XoooooooooX.","...XooooooooX.","...XXXXXXXXXX."};

        static BitmapSource RenderPixel(CursorRole role,Color color,double scale,int size){
            string[] grid=role==CursorRole.Link?PixelHand:role==CursorRole.Pan?PixelPan:PixelArrow;
            double preview=size/(double)TextureSize;Point hot=ArtworkAnchor(role);
            double block=role==CursorRole.Pan?2.5:3;
            double lead=role==CursorRole.Pan?grid[0].Length*block/2:role==CursorRole.Link?15:0;
            double top=role==CursorRole.Pan?grid.Length*block/2:0;
            Func<int,double> ex=c=>Math.Round(preview*(hot.X+scale*(c*block-lead)));
            Func<int,double> ey=r=>Math.Round(preview*(hot.Y+scale*(r*block-top)));
            bool light=IsLight(color);
            Brush outline=Solid(Rgb(light?"000000":"FFFFFF")),fill=Solid(color),shade=Solid(light?Mix(color,Rgb("000000"),0.2):Mix(color,Rgb("FFFFFF"),0.22));
            Func<int,int,char> at=(c,r)=>r>=0&&r<grid.Length&&c>=0&&c<grid[r].Length?grid[r][c]:'.';
            Action<DrawingContext,bool> paint=(dc,silhouette)=>{
                for(int r=0;r<grid.Length;r++)for(int c=0;c<grid[r].Length;c++){
                    char cell=grid[r][c];if(cell=='.')continue;
                    var rect=new Rect(ex(c),ey(r),Math.Max(0,ex(c+1)-ex(c)),Math.Max(0,ey(r+1)-ey(r)));
                    // two-tone bevel along the lower right edge
                    Brush brush=silhouette||cell=='X'?outline:at(c+1,r)=='X'&&at(c+2,r)=='.'||at(c,r+1)=='X'&&at(c,r+2)=='.'?shade:fill;
                    dc.DrawRectangle(brush,null,rect);
                }
            };
            byte[] art=Draw(size,dc=>paint(dc,false));
            byte[] mask=Draw(size,dc=>paint(dc,true));
            int drop=(int)Math.Round(2*scale*preview);
            Underlay(art,mask,size,Color.FromArgb(80,0,0,0),drop,drop,0,1);
            return FromPremultiplied(art,size,size);
        }

        // ---------------------------------------------------------------- import

        public static CursorImage Load(string path,CursorRole role){
            if(String.IsNullOrEmpty(path)||!File.Exists(path))throw new IOException("Файл курсора не найден.");
            byte[] data=ReadLimited(path);
            try {
                BitmapSource bitmap;Point? builtIn=null;bool png=false,dds=false;
                if(IsPng(data,0,data.Length)){bitmap=DecodePng(data,0,data.Length);png=true;}
                else if(data.Length>=4&&Tag(data,0)=="DDS "){
                    try{bitmap=FromDds(data);}
                    catch(ArgumentException e){throw new IOException(e.Message,e);}
                    dds=true;
                }
                else if(IsIcon(data,0,data.Length))bitmap=DecodeIcon(data,0,data.Length,out builtIn);
                else if(data.Length>=12&&Tag(data,0)=="RIFF"&&Tag(data,8)=="ACON"){
                    int start,length;FirstFrame(data,out start,out length);
                    if(IsIcon(data,start,length))bitmap=DecodeIcon(data,start,length,out builtIn);
                    else if(IsPng(data,start,length))bitmap=DecodePng(data,start,length);
                    else throw new IOException("Этот анимированный курсор не поддерживается.");
                }else throw new IOException("Поддерживаются только PNG, DDS, ICO, CUR и ANI.");
                int width,height;byte[] pixels=Straight(bitmap,out width,out height);
                if(OpaqueBox(pixels,width,height,1).IsEmpty)throw new IOException("Изображение курсора полностью прозрачное.");
                Point hotspot=role==CursorRole.Pan?AutoHotspot(bitmap,role):builtIn??AutoHotspot(bitmap,role);
                // A PNG matching the game's layout and a native-sized DDS can be installed on their existing canvas.
                if(width==TextureSize&&height==TextureSize&&(dds||png&&MatchesGameLayout(pixels,role,hotspot)))
                    hotspot=ArtworkAnchor(role);
                return new CursorImage{Bitmap=bitmap,Hotspot=hotspot};
            }
            catch(IOException){throw;}
            catch(Exception e){throw new IOException("Не удалось прочитать курсор: файл повреждён.",e);}
        }

        static bool MatchesGameLayout(byte[] pixels,CursorRole role,Point hotspot){
            Point anchor=ArtworkAnchor(role);
            if(role==CursorRole.Pan){
                var art=OpaqueBox(pixels,TextureSize,TextureSize,Threshold(pixels));
                return art.X+art.Width<=PanSpriteSize&&art.Y+art.Height<=PanSpriteSize&&
                    Math.Abs(hotspot.X-anchor.X)<=4&&Math.Abs(hotspot.Y-anchor.Y)<=4;
            }
            return Math.Abs(hotspot.X-anchor.X)<=(role==CursorRole.Link?6:2)&&Math.Abs(hotspot.Y-anchor.Y)<=2;
        }

        static byte[] ReadLimited(string path){
            try{
                using(var stream=File.OpenRead(path)){
                    if(stream.Length>MaxFileBytes)throw new InvalidDataException("Файл курсора слишком большой: максимум 4 МБ.");
                    var data=new byte[(int)stream.Length];
                    for(int read=0;read<data.Length;){int n=stream.Read(data,read,data.Length-read);if(n<=0)throw new EndOfStreamException();read+=n;}
                    return data;
                }
            }
            catch(InvalidDataException e){throw new IOException(e.Message,e);}
            catch(IOException e){throw new IOException("Не удалось прочитать файл курсора.",e);}
            catch(UnauthorizedAccessException e){throw new IOException("Нет доступа к файлу курсора.",e);}
        }
        static int U16(byte[] d,int at){return d[at]|d[at+1]<<8;}
        static int I32(byte[] d,int at){return BitConverter.ToInt32(d,at);}
        static int BigEndian(byte[] d,int at){return d[at]<<24|d[at+1]<<16|d[at+2]<<8|d[at+3];}
        static string Tag(byte[] d,int at){return new string(new[]{(char)d[at],(char)d[at+1],(char)d[at+2],(char)d[at+3]});}
        static bool IsPng(byte[] d,int start,int length){return length>=33&&d[start]==0x89&&d[start+1]==0x50&&d[start+2]==0x4E&&d[start+3]==0x47&&d[start+4]==13&&d[start+5]==10&&d[start+6]==26&&d[start+7]==10;}
        static bool IsIcon(byte[] d,int start,int length){return length>=22&&U16(d,start)==0&&(U16(d,start+2)==1||U16(d,start+2)==2)&&U16(d,start+4)>0;}
        static void CheckDimensions(long width,long height){
            if(width<1||height<1)throw new IOException("Не удалось прочитать курсор: файл повреждён.");
            if(width>MaxDimension||height>MaxDimension)throw new IOException("Изображение курсора слишком большое: максимум 1024×1024.");
        }

        static BitmapSource DecodePng(byte[] data,int start,int length){
            // Check the declared size before the decoder allocates anything.
            CheckDimensions((uint)BigEndian(data,start+16),(uint)BigEndian(data,start+20));
            using(var stream=new MemoryStream(data,start,length,false)){
                var frame=new PngBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad).Frames[0];
                CheckDimensions(frame.PixelWidth,frame.PixelHeight);
                int width,height;byte[] pixels=Straight(frame,out width,out height);
                return Bgra(pixels,width,height);
            }
        }

        sealed class IconEntry { public int Offset, Size, Width, Height, Depth, HotX, HotY; public bool Png; }
        // ICO and CUR share a layout; a CUR stores the hotspot where an ICO stores planes and bit depth.
        static BitmapSource DecodeIcon(byte[] data,int start,int length,out Point? hotspot){
            int type=U16(data,start+2),count=U16(data,start+4);
            if(count>256||6+16*count>length)throw new IOException("Не удалось прочитать курсор: файл повреждён.");
            var entries=new List<IconEntry>();
            for(int i=0;i<count;i++){
                int at=start+6+16*i,size=I32(data,at+8),offset=I32(data,at+12);
                if(size<40||offset<6||(long)offset+size>length)continue;
                var e=new IconEntry{Offset=start+offset,Size=size,HotX=U16(data,at+4),HotY=U16(data,at+6)};
                e.Png=IsPng(data,e.Offset,size);
                if(e.Png){e.Width=BigEndian(data,e.Offset+16);e.Height=BigEndian(data,e.Offset+20);e.Depth=32;}
                else{e.Width=I32(data,e.Offset+4);e.Height=I32(data,e.Offset+8)/2;e.Depth=U16(data,e.Offset+14);}
                if(e.Width<1||e.Height<1)continue;
                CheckDimensions(e.Width,e.Height);
                entries.Add(e);
            }
            // largest first, then the deepest colour; fall back when an entry cannot be decoded
            foreach(var e in entries.OrderByDescending(c=>c.Width*c.Height).ThenByDescending(c=>c.Depth)){
                BitmapSource bitmap;
                try{bitmap=e.Png?DecodePng(data,e.Offset,e.Size):DecodeDib(data,e.Offset,e.Size);}
                catch(Exception){continue;}
                hotspot=null;
                if(type==2)hotspot=new Point(Math.Min(e.HotX,bitmap.PixelWidth-1),Math.Min(e.HotY,bitmap.PixelHeight-1));
                return bitmap;
            }
            throw new IOException("Не удалось прочитать курсор: в файле нет подходящего изображения.");
        }

        // Icon bitmap: BITMAPINFOHEADER, palette, bottom-up colour rows, then a 1-bit transparency (AND) mask.
        static BitmapSource DecodeDib(byte[] d,int start,int size){
            int header=I32(d,start),width=I32(d,start+4),full=I32(d,start+8),bits=U16(d,start+14),compression=I32(d,start+16),used=I32(d,start+32);
            if(header<40||header>size||full<2)throw new IOException("Повреждён заголовок изображения курсора.");
            int height=full/2;CheckDimensions(width,height);
            if(bits!=1&&bits!=4&&bits!=8&&bits!=16&&bits!=24&&bits!=32)throw new IOException("Не поддерживается глубина цвета курсора.");
            if(compression!=0&&!(compression==3&&(bits==16||bits==32)))throw new IOException("Сжатые изображения в курсоре не поддерживаются.");
            uint red=bits==16?0x7C00u:0x00FF0000u,green=bits==16?0x03E0u:0x0000FF00u,blue=bits==16?0x001Fu:0x000000FFu;
            if(compression==3){red=(uint)I32(d,start+40);green=(uint)I32(d,start+44);blue=(uint)I32(d,start+48);}
            int colours=bits<=8?(used>0&&used<=1<<bits?used:1<<bits):Math.Max(0,Math.Min(256,used));
            long palette=(long)start+header+(compression==3&&header==40?12:0),pixelsAt=palette+colours*4L;
            int stride=(width*bits+31)/32*4,maskStride=(width+31)/32*4;
            long end=(long)start+size,maskAt=pixelsAt+(long)stride*height;
            if(maskAt>end)throw new IOException("Повреждено изображение курсора.");
            bool hasMask=maskAt+(long)maskStride*height<=end,anyAlpha=false;
            var result=new byte[width*height*4];
            for(int y=0;y<height;y++){
                int row=(int)pixelsAt+(height-1-y)*stride;
                for(int x=0;x<width;x++){
                    int to=(y*width+x)*4;
                    if(bits<=8){
                        int index=bits==8?d[row+x]:bits==4?(d[row+x/2]>>(x%2==0?4:0))&15:(d[row+x/8]>>(7-x%8))&1;
                        if(index<colours){int c=(int)palette+index*4;result[to]=d[c];result[to+1]=d[c+1];result[to+2]=d[c+2];}
                    }else if(bits==24){result[to]=d[row+x*3];result[to+1]=d[row+x*3+1];result[to+2]=d[row+x*3+2];}
                    else{
                        uint v=bits==16?(uint)U16(d,row+x*2):(uint)I32(d,row+x*4);
                        result[to]=Channel(v,blue);result[to+1]=Channel(v,green);result[to+2]=Channel(v,red);
                        if(bits==32){result[to+3]=(byte)(v>>24);anyAlpha|=result[to+3]!=0;}
                    }
                }
            }
            // A real alpha channel wins; otherwise the AND mask decides.
            if(anyAlpha)return Bgra(result,width,height);
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                int to=(y*width+x)*4;
                bool masked=hasMask&&(d[(int)maskAt+(height-1-y)*maskStride+x/8]&(0x80>>(x%8)))!=0;
                if(!masked){result[to+3]=255;continue;}
                // Masked but coloured means "invert the screen"; show it as solid black.
                bool invert=bits<32&&(result[to]|result[to+1]|result[to+2])!=0;
                result[to]=result[to+1]=result[to+2]=0;result[to+3]=(byte)(invert?255:0);
            }
            return Bgra(result,width,height);
        }
        static byte Channel(uint value,uint mask){
            if(mask==0)return 0;
            int shift=0;while((mask>>shift&1)==0)shift++;
            uint max=mask>>shift;
            return (byte)(((ulong)((value&mask)>>shift)*255+max/2)/max);
        }

        // RIFF ACON: the first displayed frame is seq[0] (or simply the first "icon" chunk).
        static void FirstFrame(byte[] d,out int start,out int length){
            var frames=new List<KeyValuePair<int,int>>();int first=0;
            for(long at=12;at+8<=d.Length;){
                string id=Tag(d,(int)at);long size=(uint)I32(d,(int)at+4),body=at+8;
                if(body+size>d.Length)break;
                if(id=="seq "&&size>=4)first=I32(d,(int)body);
                else if(id=="LIST"&&size>=4&&Tag(d,(int)body)=="fram"){
                    for(long sub=body+4;sub+8<=body+size;){
                        long n=(uint)I32(d,(int)sub+4);if(sub+8+n>body+size)break;
                        if(Tag(d,(int)sub)=="icon")frames.Add(new KeyValuePair<int,int>((int)sub+8,(int)n));
                        sub+=8+n+(n&1);
                    }
                }
                at=body+size+(size&1);
            }
            if(frames.Count==0)throw new IOException("В анимированном курсоре нет кадров.");
            var frame=frames[first>=0&&first<frames.Count?first:0];start=frame.Key;length=frame.Value;
        }

        public static Dictionary<CursorRole,string> WindowsSchemeFiles(){
            var result=new Dictionary<CursorRole,string>();
            try{
                using(var key=Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors")){
                    if(key==null)return result;
                    foreach(var pair in new[]{new{Role=CursorRole.Pointer,Name="Arrow"},new{Role=CursorRole.Link,Name="Hand"},new{Role=CursorRole.Pan,Name="SizeAll"}}){
                        string value=key.GetValue(pair.Name) as string;
                        if(String.IsNullOrWhiteSpace(value))continue;
                        string file=Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
                        string ext;try{ext=Path.GetExtension(file).ToLowerInvariant();}catch(ArgumentException){continue;}
                        if((ext==".cur"||ext==".ani")&&Path.IsPathRooted(file)&&File.Exists(file))result[pair.Role]=file;
                    }
                }
            }
            catch(System.Security.SecurityException){}
            catch(UnauthorizedAccessException){}
            catch(IOException){}
            return result;
        }

        // ---------------------------------------------------------------- composition

        public static Point AutoHotspot(BitmapSource bitmap,CursorRole role){
            if(bitmap==null)throw new ArgumentNullException("bitmap");
            int width,height;byte[] px=Straight(bitmap,out width,out height);
            int threshold=Threshold(px);
            if(role==CursorRole.Pointer){
                int best=int.MaxValue;var spot=new Point(0,0);
                for(int y=0;y<height;y++)for(int x=0;x<width;x++)if(px[(y*width+x)*4+3]>=threshold&&x+y<best){best=x+y;spot=new Point(x,y);}
                return spot;
            }
            if(role==CursorRole.Link){
                for(int y=0;y<height;y++){
                    int from=-1,bestFrom=0,bestLength=0;
                    for(int x=0;x<=width;x++){
                        bool on=x<width&&px[(y*width+x)*4+3]>=threshold;
                        if(on&&from<0)from=x;
                        if(!on&&from>=0){if(x-from>bestLength){bestFrom=from;bestLength=x-from;}from=-1;}
                    }
                    if(bestLength>0)return new Point(Math.Min(width-1,bestFrom+bestLength/2),y);
                }
                return new Point(0,0);
            }
            Int32Rect box=OpaqueBox(px,width,height,threshold);
            return box.IsEmpty?new Point(0,0):new Point(box.X+box.Width/2,box.Y+box.Height/2);
        }

        internal static Point UpgradePanHotspot(BitmapSource bitmap,Point old){
            int width,height;byte[] px=Straight(bitmap,out width,out height);
            Int32Rect box=OpaqueBox(px,width,height,Threshold(px));
            return !box.IsEmpty&&old==new Point(box.X,box.Y)?AutoHotspot(bitmap,CursorRole.Pan):old;
        }

        public static BitmapSource Compose(CursorImage source,CursorRole role,int sizePercent){
            CheckPercent(sizePercent);CheckSource(source);
            int width,height;byte[] px=Straight(source.Bitmap,out width,out height);
            Int32Rect box=OpaqueBox(px,width,height,Math.Min(32,Threshold(px)));
            if(box.IsEmpty)throw new ArgumentException("Изображение курсора полностью прозрачное.");
            Point anchor=ArtworkAnchor(role);
            bool native=width==TextureSize&&height==TextureSize&&source.Hotspot==anchor;
            // Ready textures keep their canvas. Other pictures only shrink when they need to fit.
            if(native&&sizePercent==100)return Bgra(px,width,height);
            Point aim=native?anchor:Snap(box,source.Hotspot,role);
            double maximum=native?1:FitScale(box,aim,role);
            double scale=maximum*sizePercent/100.0;
            if(sizePercent<50)scale=Math.Min(maximum,Math.Max(scale,1.0/Math.Max(box.Width,box.Height)));
            var texture=Resample(px,width,height,scale,aim,anchor);
            var drawn=new byte[TextureSize*TextureSize*4];texture.CopyPixels(drawn,TextureSize*4,0);
            int peak=3;
            for(int i=3;i<drawn.Length;i+=4){
                if(drawn[i]>=64)return texture;
                if(drawn[i]>drawn[peak])peak=i;
            }
            // A thin cursor can cover too little of each texel at the smallest sizes. Keep one visible texel.
            if(sizePercent<50&&drawn[peak]>0&&ClippedFraction(source,role)<1){
                drawn[peak]=64;
                return Bgra(drawn,TextureSize,TextureSize);
            }
            throw new ArgumentException("Курсор получился бы невидимым: выбери другую точку клика.");
        }

        // A click point a hair inside the outline (macOS arrows have one) would shave the tip off, because the
        // game draws nothing left of or above it. Aim from the edge of the art instead when that moves the click
        // by no more than a few texture pixels (about two game units).
        static Point Snap(Int32Rect box,Point hot,CursorRole role){
            if(role==CursorRole.Pan)return hot;
            // At most one texture pixel (half a game unit): enough to keep a hairline outline above the tip,
            // too little to move the click point noticeably. Larger snaps made small cursors click off target.
            const double Slack=1;
            double scale=FitScale(box,hot,role);
            var aim=hot;
            if(role!=CursorRole.Link&&hot.X>box.X&&(hot.X-box.X)*scale<=Slack)aim.X=box.X;
            if(hot.Y>box.Y&&(hot.Y-box.Y)*scale<=Slack)aim.Y=box.Y;
            return aim;
        }

        public static double ClippedFraction(CursorImage source,CursorRole role){
            CheckSource(source);
            // Both sides of the beam hand's anchor have room, so FitScale fits the entire picture.
            if(role==CursorRole.Pan)return 0;
            int width,height;byte[] px=Straight(source.Bitmap,out width,out height);
            int threshold=Threshold(px),total=0,lost=0;
            Int32Rect box=OpaqueBox(px,width,height,Math.Min(32,threshold));
            Point aim=box.IsEmpty?source.Hotspot:Snap(box,source.Hotspot,role);
            // Left of a link hotspot there are 16 texture pixels, and Compose shrinks the art to fit them,
            // so only what is above the fingertip is lost. The pointer can lose both sides.
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                if(px[(y*width+x)*4+3]<threshold)continue;
                total++;
                if(y+0.5<aim.Y||(role!=CursorRole.Link&&x+0.5<aim.X))lost++;
            }
            return total==0?0:lost/(double)total;
        }

        static void CheckPercent(int percent){if(percent<10||percent>100)throw new ArgumentException("Размер курсора: от 10 до 100%.");}
        static void CheckSource(CursorImage source){
            if(source==null||source.Bitmap==null)throw new ArgumentNullException("source");
            if(source.Bitmap.PixelWidth>MaxDimension||source.Bitmap.PixelHeight>MaxDimension)throw new ArgumentException("Изображение курсора слишком большое: максимум 1024×1024.");
            Point h=source.Hotspot;
            if(!(h.X>=0&&h.Y>=0&&h.X<=source.Bitmap.PixelWidth&&h.Y<=source.Bitmap.PixelHeight))throw new ArgumentException("Точка клика за пределами изображения.");
        }
        static int Threshold(byte[] px){
            int max=0;for(int i=3;i<px.Length;i+=4)if(px[i]>max)max=px[i];
            return max>=128?128:Math.Max(1,(max+1)/2);
        }
        static Int32Rect OpaqueBox(byte[] px,int width,int height,int threshold){
            int left=width,top=height,right=-1,bottom=-1;
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)if(px[(y*width+x)*4+3]>=threshold){
                if(x<left)left=x;if(x>right)right=x;if(y<top)top=y;if(y>bottom)bottom=y;
            }
            return right<0?Int32Rect.Empty:new Int32Rect(left,top,right-left+1,bottom-top+1);
        }
        // Keep native resolution when the visible art fits. For the beam hand, fit the shared sprite region.
        static double FitScale(Int32Rect box,Point hot,CursorRole role){
            Point anchor=ArtworkAnchor(role);
            int limit=role==CursorRole.Pan?PanSpriteSize:TextureSize;
            double scale=Math.Min(1,(role==CursorRole.Pointer?59.0:role==CursorRole.Link?43.0:34.0)/box.Height);
            double right=box.X+box.Width-hot.X,below=box.Y+box.Height-hot.Y,left=hot.X-box.X,above=hot.Y-box.Y;
            if(right>0)scale=Math.Min(scale,(limit-anchor.X)/right);
            if(below>0)scale=Math.Min(scale,(limit-anchor.Y)/below);
            if(anchor.X>0&&left>0)scale=Math.Min(scale,anchor.X/left);
            if(anchor.Y>0&&above>0)scale=Math.Min(scale,anchor.Y/above);
            return scale;
        }
        // Catmull-Rom in premultiplied space (widened when shrinking), mapping source hotspot to game hotspot.
        static BitmapSource Resample(byte[] px,int width,int height,double scale,Point from,Point to){
            const int n=TextureSize;
            double dx=to.X-from.X,dy=to.Y-from.Y;
            if(scale==1&&dx==Math.Truncate(dx)&&dy==Math.Truncate(dy)){
                var placed=new byte[n*n*4];
                int sx=Math.Max(0,-(int)dx),tx=Math.Max(0,(int)dx);
                int rowWidth=Math.Min(width-sx,n-tx);
                if(rowWidth>0)for(int y=Math.Max(0,-(int)dy);y<height&&y+dy<n;y++)
                    Buffer.BlockCopy(px,(y*width+sx)*4,placed,((y+(int)dy)*n+tx)*4,rowWidth*4);
                return Bgra(placed,n,n);
            }
            var rows=new float[height*n*4];
            double spread=Math.Max(1,1/scale);
            for(int x=0;x<n;x++){
                int first;float[] weights=Weights((x+0.5-to.X)/scale+from.X,spread,out first);
                for(int y=0;y<height;y++)for(int i=0;i<weights.Length;i++){
                    int sx=first+i;if(sx<0||sx>=width)continue;
                    int s=(y*width+sx)*4,t=(y*n+x)*4;float a=px[s+3]/255f*weights[i];
                    rows[t]+=px[s]*a;rows[t+1]+=px[s+1]*a;rows[t+2]+=px[s+2]*a;rows[t+3]+=255*a;
                }
            }
            var result=new byte[n*n*4];var sum=new double[4];
            for(int y=0;y<n;y++){
                int first;float[] weights=Weights((y+0.5-to.Y)/scale+from.Y,spread,out first);
                for(int x=0;x<n;x++){
                    sum[0]=sum[1]=sum[2]=sum[3]=0;
                    for(int i=0;i<weights.Length;i++){
                        int sy=first+i;if(sy<0||sy>=height)continue;
                        int s=(sy*n+x)*4;for(int c=0;c<4;c++)sum[c]+=rows[s+c]*weights[i];
                    }
                    int t=(y*n+x)*4;double alpha=Math.Min(255,sum[3]);
                    if(alpha<1.5)continue;
                    for(int c=0;c<3;c++)result[t+c]=Clamp(sum[c]*255/sum[3]);
                    result[t+3]=Clamp(alpha);
                }
            }
            return Bgra(result,n,n);
        }
        static float[] Weights(double centre,double spread,out int first){
            first=(int)Math.Floor(centre-2*spread-0.5);
            int last=(int)Math.Ceiling(centre+2*spread-0.5);
            var weights=new float[last-first+1];double total=0;
            for(int i=0;i<weights.Length;i++){
                double t=Math.Abs(first+i+0.5-centre)/spread;
                double w=t<1?1.5*t*t*t-2.5*t*t+1:t<2?-0.5*t*t*t+2.5*t*t-4*t+2:0;
                weights[i]=(float)w;total+=w;
            }
            for(int i=0;i<weights.Length;i++)weights[i]=(float)(weights[i]/total);
            return weights;
        }

        // ---------------------------------------------------------------- DDS

        // Uncompressed BGRA, 128-byte header: the same layout as the crosshair tint textures.
        public static byte[] ToDds(BitmapSource texture){
            if(texture==null||texture.PixelWidth!=TextureSize||texture.PixelHeight!=TextureSize)throw new ArgumentException("Текстура курсора должна быть 64×64.");
            int width,height;byte[] px=Straight(texture,out width,out height);
            var data=new byte[128+px.Length];
            using(var writer=new BinaryWriter(new MemoryStream(data))){
                writer.Write(0x20534444);writer.Write(124);writer.Write(0x100F);writer.Write(height);writer.Write(width);writer.Write(width*4);
                writer.BaseStream.Position=76;writer.Write(32);writer.Write(0x41);writer.Write(0);writer.Write(32);
                writer.Write(0x00FF0000);writer.Write(0x0000FF00);writer.Write(0x000000FF);writer.Write(unchecked((int)0xFF000000));writer.Write(0x1000);
            }
            Buffer.BlockCopy(px,0,data,128,px.Length);
            return data;
        }
        public static BitmapSource FromDds(byte[] dds){
            int width,height;
            byte[] px=CursorDds.Decode(dds,out width,out height);
            return Bgra(px,width,height);
        }

        // ---------------------------------------------------------------- pixels and colours

        static BitmapSource Bgra(byte[] px,int width,int height){
            var image=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,px,width*4);image.Freeze();return image;
        }
        static byte[] Straight(BitmapSource bitmap,out int width,out int height){
            width=bitmap.PixelWidth;height=bitmap.PixelHeight;
            bool premultiplied=bitmap.Format==PixelFormats.Pbgra32;
            BitmapSource source=premultiplied||bitmap.Format==PixelFormats.Bgra32?bitmap:new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
            var px=new byte[width*height*4];source.CopyPixels(px,width*4,0);
            if(premultiplied)Unpremultiply(px);
            return px;
        }
        static void Unpremultiply(byte[] px){
            for(int i=0;i<px.Length;i+=4){
                int a=px[i+3];
                for(int c=0;c<3;c++)px[i+c]=a==0?(byte)0:(byte)Math.Min(255,(px[i+c]*255+a/2)/a);
            }
        }
        static BitmapSource FromPremultiplied(byte[] px,int width,int height){Unpremultiply(px);return Bgra(px,width,height);}
        static byte Clamp(double value){return (byte)(value<=0?0:value>=255?255:value+0.5);}
        static Color Rgb(string hex){return Color.FromRgb(Convert.ToByte(hex.Substring(0,2),16),Convert.ToByte(hex.Substring(2,2),16),Convert.ToByte(hex.Substring(4,2),16));}
        static Color Alpha(Color c,byte alpha){return Color.FromArgb(alpha,c.R,c.G,c.B);}
        static Color Mix(Color a,Color b,double t){return Color.FromRgb(Clamp(a.R+(b.R-a.R)*t),Clamp(a.G+(b.G-a.G)*t),Clamp(a.B+(b.B-a.B)*t));}
        static double Luma(Color c){return (0.299*c.R+0.587*c.G+0.114*c.B)/255;}
        static bool IsLight(Color c){return Luma(c)>0.56;}
        static Brush Solid(Color c){var b=new SolidColorBrush(c);b.Freeze();return b;}
        static Brush Vertical(Color top,Color bottom){var b=new LinearGradientBrush(top,bottom,new Point(0,0),new Point(0,1));b.Freeze();return b;}
        static Brush Diagonal(Color from,Color to){var b=new LinearGradientBrush(from,to,new Point(0,0),new Point(1,1));b.Freeze();return b;}
    }
}
