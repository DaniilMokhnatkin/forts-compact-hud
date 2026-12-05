using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FortsSetup;

// Console tests for CursorArt. Argument: repository root (temporary files go to build\).
// Reads the user's Windows cursor scheme when present; never writes outside the temporary folder.
static class CursorTests {
    static int checks;
    static string temp;
    static void Check(bool value,string text){if(!value)throw new Exception(text);Console.WriteLine("PASS "+text);checks++;}
    static void Reject(Action action,string text){try{action();}catch(ArgumentException){Check(true,text);return;}throw new Exception(text);}
    // Unreadable files must surface as IOException with a Russian explanation, never as a decoder crash.
    static void RejectFile(byte[] data,string name,string text){
        string path=Save(name,data);
        try{CursorArt.Load(path,CursorRole.Pointer);}
        catch(IOException e){Check(e.Message.Any(c=>c>='а'&&c<='я'),text+" ("+e.Message+")");return;}
        throw new Exception(text);
    }
    static string Save(string name,byte[] data){string path=Path.Combine(temp,name);File.WriteAllBytes(path,data);return path;}

    // ------------------------------------------------------------ pixel helpers
    static byte[] Pixels(BitmapSource b){
        if(b.Format!=PixelFormats.Bgra32)throw new Exception("bitmap is not straight BGRA32: "+b.Format);
        var p=new byte[b.PixelWidth*b.PixelHeight*4];b.CopyPixels(p,b.PixelWidth*4,0);return p;
    }
    static int A(byte[] p,int size,int x,int y){return p[(y*size+x)*4+3];}
    static Int32Rect Box(byte[] p,int size,int threshold){
        int l=size,t=size,r=-1,b=-1;
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)if(A(p,size,x,y)>=threshold){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);}
        return r<0?Int32Rect.Empty:new Int32Rect(l,t,r-l+1,b-t+1);
    }
    static bool Near(byte[] p,int size,int hx,int hy,int reach){
        for(int y=Math.Max(0,hy-reach);y<=Math.Min(size-1,hy+reach);y++)for(int x=Math.Max(0,hx-reach);x<=Math.Min(size-1,hx+reach);x++)if(A(p,size,x,y)>=128)return true;
        return false;
    }
    static int FarEdgeAlpha(byte[] p,int size){int m=0;for(int i=0;i<size;i++)m=Math.Max(m,Math.Max(A(p,size,size-1,i),A(p,size,i,size-1)));return m;}
    static int Luma(byte[] p,int size,int x,int y){int i=(y*size+x)*4;return (p[i+2]*299+p[i+1]*587+p[i]*114)/1000;}

    static BitmapSource Image(int w,int h,Func<int,int,bool> opaque){
        var p=new byte[w*h*4];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(opaque(x,y)){int i=(y*w+x)*4;p[i]=40;p[i+1]=200;p[i+2]=250;p[i+3]=255;}
        var b=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,p,w*4);b.Freeze();return b;
    }
    // arrow with its tip at (4,3), a finger-and-palm hand, and a plain block
    static bool ArrowAt(int x,int y){return y>=3&&y<25&&x>=4&&x-4<=(y-3)*0.7;}
    static bool HandAt(int x,int y){return (x>=10&&x<16&&y>=2&&y<20)||(x>=4&&x<27&&y>=14&&y<28);}
    static bool BlockAt(int x,int y){return x>=5&&x<25&&y>=6&&y<22;}

    static byte[] Png(BitmapSource b){var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(b));using(var s=new MemoryStream()){enc.Save(s);return s.ToArray();}}

    // ------------------------------------------------------------ synthetic cursor files
    // value: ARGB for 24/32 bit, palette index otherwise. Rows are stored bottom-up like in real files.
    static byte[] Dib(int w,int h,int bits,Func<int,int,uint> value,Func<int,int,bool> masked){
        var palette=new uint[]{0x000000,0xFFFFFF,0xFF0000,0x00FF00};
        using(var s=new MemoryStream())using(var o=new BinaryWriter(s)){
            o.Write(40);o.Write(w);o.Write(h*2);o.Write((short)1);o.Write((short)bits);for(int i=0;i<6;i++)o.Write(0);
            if(bits<=8)for(int i=0;i<(1<<bits);i++)o.Write(i<palette.Length?(int)palette[i]:0);
            int stride=(w*bits+31)/32*4,maskStride=(w+31)/32*4;
            for(int y=h-1;y>=0;y--){
                var row=new byte[stride];
                for(int x=0;x<w;x++){
                    uint v=value(x,y);
                    if(bits==32)Array.Copy(BitConverter.GetBytes(v),0,row,x*4,4);
                    else if(bits==24)Array.Copy(BitConverter.GetBytes(v),0,row,x*3,3);
                    else if(bits==8)row[x]=(byte)v;
                    else if(bits==4)row[x/2]|=(byte)(v<<(x%2==0?4:0));
                    else row[x/8]|=(byte)(v<<(7-x%8));
                }
                o.Write(row);
            }
            for(int y=h-1;y>=0;y--){var row=new byte[maskStride];for(int x=0;x<w;x++)if(masked(x,y))row[x/8]|=(byte)(0x80>>(x%8));o.Write(row);}
            return s.ToArray();
        }
    }
    sealed class Entry{public int W,H,HotX,HotY;public byte[] Data;public Entry(int w,int h,int x,int y,byte[] data){W=w;H=h;HotX=x;HotY=y;Data=data;}}
    static byte[] Icon(int type,params Entry[] entries){
        using(var s=new MemoryStream())using(var o=new BinaryWriter(s)){
            o.Write((short)0);o.Write((short)type);o.Write((short)entries.Length);
            int offset=6+16*entries.Length;
            foreach(var e in entries){
                o.Write((byte)(e.W==256?0:e.W));o.Write((byte)(e.H==256?0:e.H));o.Write((short)0);
                o.Write((short)(type==2?e.HotX:1));o.Write((short)(type==2?e.HotY:32));o.Write(e.Data.Length);o.Write(offset);offset+=e.Data.Length;
            }
            foreach(var e in entries)o.Write(e.Data);
            return s.ToArray();
        }
    }
    static byte[] Chunk(string id,byte[] data){
        var r=new List<byte>(id.Select(c=>(byte)c));r.AddRange(BitConverter.GetBytes(data.Length));r.AddRange(data);if(data.Length%2==1)r.Add(0);return r.ToArray();
    }
    static byte[] Ani(int[] sequence,params byte[][] frames){
        var body=new List<byte>("ACON".Select(c=>(byte)c));
        body.AddRange(Chunk("anih",new[]{36,frames.Length,frames.Length,0,0,0,0,10,1}.SelectMany(BitConverter.GetBytes).ToArray()));
        if(sequence!=null)body.AddRange(Chunk("seq ",sequence.SelectMany(BitConverter.GetBytes).ToArray()));
        var list=new List<byte>("fram".Select(c=>(byte)c));foreach(var f in frames)list.AddRange(Chunk("icon",f));
        body.AddRange(Chunk("LIST",list.ToArray()));
        return Chunk("RIFF",body.ToArray());
    }

    // ------------------------------------------------------------ tests
    static void CursorRegression(){
        var full=Box(Pixels(CursorArt.RenderStock("classic",CursorRole.Pan,"white",100)),64,128);
        var half=Box(Pixels(CursorArt.RenderStock("classic",CursorRole.Pan,"white",50)),64,128);
        Check(Math.Abs(full.X+full.Width/2.0-half.X-half.Width/2.0)<=1
            &&Math.Abs(full.Y+full.Height/2.0-half.Y-half.Height/2.0)<=1,
            "shrinking the beam hand keeps it centred in the game's 40x40 sprite region");
        foreach(var role in CursorArt.Roles){
            var stock=CursorArt.RenderStock("classic",role,"white",100);
            foreach(var path in new[]{Save("stock.png",Png(stock)),Save("stock.dds",CursorArt.ToDds(stock))}){
                var imported=CursorArt.Load(path,role);
                Check(Pixels(CursorArt.Compose(imported,role,100)).SequenceEqual(Pixels(stock)),
                    "reimporting the "+role+" "+Path.GetExtension(path)+" at 100% preserves every pixel");
            }
        }
        var loose=Image(64,64,(x,y)=>x>=28&&x<40&&y>=26&&y<42);
        var hand=CursorArt.Load(Save("unpositioned.png",Png(loose)),CursorRole.Pan);
        var placed=Box(Pixels(CursorArt.Compose(hand,CursorRole.Pan,100)),64,128);
        Check(placed==new Int32Rect(14,12,12,16),"a 64x64 PNG outside the beam sprite is centred at native resolution");
        foreach(var set in CursorArt.Sets)foreach(var role in CursorArt.Roles){
            var tiny=Box(Pixels(CursorArt.RenderStock(set.Id,role,set.DefaultColor,10)),64,64);
            Check(!tiny.IsEmpty&&tiny.Width<=7&&tiny.Height<=7,set.Id+" "+role+" is visible at 10%");
            if(role==CursorRole.Pan)Check(Math.Abs(tiny.X+tiny.Width/2.0-20)<=1&&Math.Abs(tiny.Y+tiny.Height/2.0-20)<=1,
                set.Id+" beam hand stays centred at 10%");
        }
        var pixel=new CursorImage{Bitmap=Image(1,1,(x,y)=>true),Hotspot=new Point(0,0)};
        var smallest=Box(Pixels(CursorArt.Compose(pixel,CursorRole.Pointer,10)),64,64);
        Check(smallest==new Int32Rect(0,0,1,1),"the smallest import retains a visible pixel");
    }

    static void Contract(){
        Check(CursorArt.TextureSize==64&&CursorArt.Roles.SequenceEqual(new[]{CursorRole.Pointer,CursorRole.Link,CursorRole.Pan}),"texture size and role order");
        Check(String.Join(",",CursorArt.Roles.Select(CursorArt.FileName))=="mouse_normal.dds,mouse_link.dds,mouse_pan.dds","game file names");
        Check(CursorArt.GameHotspot(CursorRole.Pointer)==new Point(0,0)&&CursorArt.GameHotspot(CursorRole.Link)==new Point(16,0)&&CursorArt.GameHotspot(CursorRole.Pan)==new Point(0,0),"game hotspots");
        Check(String.Join(",",CursorArt.Sets.Select(s=>s.Id))=="tahoe,classic,bold,neon,crystal,pixel,mushroom","stock set ids and order");
        Check(CursorArt.Sets.All(s=>!String.IsNullOrEmpty(s.Title)&&CursorArt.Colors.ContainsKey(s.DefaultColor)&&s.Tintable==(s.Id!="mushroom")),"titles, default colours and tintability");
        Check(String.Join(" ",CursorArt.Colors.Select(c=>c.Key+":"+c.Value))=="black:1C1C1E white:FFFFFF blue:0A84FF purple:BF5AF2 pink:FF375F red:FF453A orange:FF9F0A yellow:FFD60A green:30D158 cyan:64D2FF","colour table");
    }

    static void Stock(){
        var heights=new Dictionary<CursorRole,int[]>{{CursorRole.Pointer,new[]{52,63}},{CursorRole.Link,new[]{39,48}},{CursorRole.Pan,new[]{29,40}}};
        foreach(var set in CursorArt.Sets){
            int renders=0,worstEdge=0;var sizes=new List<string>();
            foreach(var role in CursorArt.Roles){
                Point hot=CursorArt.GameHotspot(role);
                foreach(string color in CursorArt.Colors.Keys)foreach(int percent in new[]{100,75,50}){
                    string what=set.Id+" "+role+" "+color+" "+percent;
                    var image=CursorArt.RenderStock(set.Id,role,color,percent);
                    if(image.PixelWidth!=64||image.PixelHeight!=64||!image.IsFrozen)throw new Exception("size/frozen "+what);
                    var p=Pixels(image);var box=Box(p,64,128);
                    if(box.IsEmpty)throw new Exception("empty "+what);
                    if(role!=CursorRole.Pan&&!Near(p,64,(int)hot.X,(int)hot.Y,1))throw new Exception("click point is not covered "+what);
                    if(role==CursorRole.Pan&&(Math.Abs(box.X+box.Width/2.0-20)>1.5||Math.Abs(box.Y+box.Height/2.0-20)>1.5||
                        box.X+box.Width>40||box.Y+box.Height>40))throw new Exception("pan art is not centred in the beam sprite "+what+" "+box);
                    if(box.X+box.Width>63||box.Y+box.Height>63)throw new Exception("art touches the far edge "+what+" "+box);
                    // Only the finger's far side may be near column 0; nothing of a link hand is cut on the left.
                    if(role==CursorRole.Link&&Enumerable.Range(0,64).Any(y=>A(p,64,0,y)>=200))throw new Exception("link art is cut on the left "+what);
                    worstEdge=Math.Max(worstEdge,FarEdgeAlpha(p,64));
                    // The auto hotspot of our own art has to find the click point again.
                    Point auto=CursorArt.AutoHotspot(image,role);
                    if(role!=CursorRole.Pan&&(Math.Abs(auto.X-hot.X)>2||Math.Abs(auto.Y-hot.Y)>2))throw new Exception("auto hotspot "+auto+" for "+what);
                    if(percent==100){
                        int height=box.Height;
                        if(height<heights[role][0]||height>heights[role][1])throw new Exception("height "+height+" for "+what);
                        if(color==set.DefaultColor)sizes.Add(role+" "+box.X+".."+(box.X+box.Width-1)+" x "+box.Y+".."+(box.Y+height-1));
                    }else if(color==set.DefaultColor){
                        double full=Box(Pixels(CursorArt.RenderStock(set.Id,role,color,100)),64,128).Height;
                        if(Math.Abs(box.Height-full*percent/100)>3.5)throw new Exception("scaled height "+box.Height+" of "+full+" for "+what);
                    }
                    renders++;
                }
                var a=Pixels(CursorArt.RenderStock(set.Id,role,"black",100));
                if(!a.SequenceEqual(Pixels(CursorArt.RenderStock(set.Id,role,"black",100))))throw new Exception("not deterministic "+set.Id+" "+role);
                bool same=a.SequenceEqual(Pixels(CursorArt.RenderStock(set.Id,role,"yellow",100)));
                if(same!=!set.Tintable)throw new Exception("tint behaviour "+set.Id+" "+role);
                if(!Pixels(CursorArt.RenderStock(set.Id,role,null,100)).SequenceEqual(Pixels(CursorArt.RenderStock(set.Id,role,set.DefaultColor,100))))throw new Exception("default colour "+set.Id);
                var preview=CursorArt.RenderPreview(set.Id,role,set.DefaultColor,128);
                var q=Pixels(preview);
                if(preview.PixelWidth!=128||preview.PixelHeight!=128||(role!=CursorRole.Pan&&!Near(q,128,(int)hot.X*2,0,2)))throw new Exception("preview "+set.Id+" "+role);
                var qb=Box(q,128,128);
                if(qb.X+qb.Width>126||qb.Y+qb.Height>126)throw new Exception("preview art touches the far edge "+set.Id+" "+role);
            }
            // soft shadows and glows may fade to the edge but must be faint there
            Check(worstEdge<48,set.Id+": "+renders+" renders keep the click point, size, colour rules; max alpha on right/bottom edge "+worstEdge);
            Console.WriteLine("     "+String.Join("; ",sizes));
        }
        foreach(string id in new[]{"tahoe","classic","bold"}){
            // the left edge of the arrow is outline (bold has a 1.5 px ring outside it); it must contrast with the fill
            var dark=Pixels(CursorArt.RenderStock(id,CursorRole.Pointer,"black",100));
            var light=Pixels(CursorArt.RenderStock(id,CursorRole.Pointer,"white",100));
            int x=id=="bold"?3:1;
            Check(Luma(dark,64,x,24)>200&&Luma(dark,64,10,24)<80&&Luma(light,64,x,24)<80&&Luma(light,64,10,24)>200,id+": dark fill gets a light outline and light fill a dark one");
        }
        foreach(var role in CursorArt.Roles){
            var image=CursorArt.RenderGameDefault(role);var p=Pixels(image);var box=Box(p,64,128);Point hot=CursorArt.GameHotspot(role);
            Check(image.PixelWidth==64&&(role==CursorRole.Pan||Near(p,64,(int)hot.X,0,1))&&box.X+box.Width<64&&box.Y+box.Height<64,"game default "+role+" "+box.X+".."+(box.X+box.Width-1)+" x "+box.Y+".."+(box.Y+box.Height-1));
        }
        Reject(()=>CursorArt.RenderStock("nope",CursorRole.Pointer,"black",100),"reject unknown set");
        Reject(()=>CursorArt.RenderStock("tahoe",CursorRole.Pointer,"teal",100),"reject unknown colour");
        Reject(()=>CursorArt.RenderStock("tahoe",CursorRole.Pointer,"black",9),"reject size below 10 percent");
        Reject(()=>CursorArt.RenderStock("tahoe",CursorRole.Pointer,"black",101),"reject size above 100 percent");
        Reject(()=>CursorArt.RenderPreview("tahoe",CursorRole.Pointer,"black",Double.NaN),"reject invalid preview size");
    }

    static void Dds(string root){
        var art=CursorArt.RenderStock("crystal",CursorRole.Link,"blue",100);
        byte[] dds=CursorArt.ToDds(art);
        Check(dds.Length==16512,"DDS is exactly 16512 bytes");
        Func<int,int> at=i=>BitConverter.ToInt32(dds,i);
        Check(at(0)==0x20534444&&at(4)==124&&at(8)==0x100F&&at(12)==64&&at(16)==64&&at(20)==256&&at(76)==32&&at(80)==0x41&&at(84)==0&&at(88)==32
            &&at(92)==0x00FF0000&&at(96)==0x0000FF00&&at(100)==0x000000FF&&at(104)==unchecked((int)0xFF000000)&&at(108)==0x1000,"DDS header fields");
        string sample=Path.Combine(root,@"setup\payload\crosshairs\cross\tint.dds");
        if(File.Exists(sample))Check(File.ReadAllBytes(sample).Take(128).SequenceEqual(dds.Take(128)),"DDS header is byte-identical to the shipped crosshair tint.dds");
        Check(dds.Skip(128).SequenceEqual(Pixels(art)),"DDS body is the straight-alpha BGRA pixels");
        var back=CursorArt.FromDds(dds);
        Check(back.PixelWidth==64&&Pixels(back).SequenceEqual(Pixels(art))&&CursorArt.ToDds(back).SequenceEqual(dds),"FromDds/ToDds round trip");
        // premultiplied input (as RenderTargetBitmap produces) must be stored with straight alpha
        var premultiplied=new byte[64*64*4];premultiplied[0]=premultiplied[1]=premultiplied[2]=premultiplied[3]=128;
        byte[] converted=CursorArt.ToDds(BitmapSource.Create(64,64,96,96,PixelFormats.Pbgra32,null,premultiplied,256));
        Check(converted[128]==255&&converted[129]==255&&converted[130]==255&&converted[131]==128,"premultiplied pixels are converted to straight alpha");
        var wide=new byte[128+8*4*4];
        Buffer.BlockCopy(dds,0,wide,0,128);
        Buffer.BlockCopy(BitConverter.GetBytes(4),0,wide,12,4);
        Buffer.BlockCopy(BitConverter.GetBytes(8),0,wide,16,4);
        Buffer.BlockCopy(BitConverter.GetBytes(32),0,wide,20,4);
        var small=CursorArt.FromDds(wide);
        Check(small.PixelWidth==8&&small.PixelHeight==4,"FromDds reads other sizes");
        Reject(()=>CursorArt.ToDds(CursorArt.RenderPreview("tahoe",CursorRole.Pointer,null,128)),"reject non 64x64 texture");
        Reject(()=>CursorArt.FromDds(dds.Take(1000).ToArray()),"reject truncated DDS");
        Reject(()=>CursorArt.FromDds(new byte[200]),"reject data without DDS magic");
        string compressed=Path.Combine(root,@"setup\payload\crosshairs\cross\mouse_target.dds");
        if(File.Exists(compressed))Check(CursorArt.Load(compressed,CursorRole.Pointer).Bitmap.PixelWidth==64,"load the project's compressed DDS");
        // A 4x4 BC7 mode-6 block with both endpoints set to BGRA(10,20,30,40).
        var bc7=new byte[148+16];
        Buffer.BlockCopy(dds,0,bc7,0,128);
        foreach(var field in new[]{new[]{8,0x81007},new[]{12,4},new[]{16,4},new[]{20,16},new[]{80,4},new[]{84,0x30315844},
            new[]{128,98},new[]{132,3},new[]{140,1}})Buffer.BlockCopy(BitConverter.GetBytes(field[1]),0,bc7,field[0],4);
        ulong bits=0x40;int shift=7;
        foreach(int value in new[]{15,15,10,10,5,5,20,20}){bits|=(ulong)value<<shift;shift+=7;}
        Buffer.BlockCopy(BitConverter.GetBytes(bits),0,bc7,148,8);
        var decoded=CursorArt.Load(Save("bc7.dds",bc7),CursorRole.Pointer);
        Check(Pixels(decoded.Bitmap).SequenceEqual(Enumerable.Range(0,16).SelectMany(i=>new byte[]{10,20,30,40})),"BC7 import preserves colour and alpha");
        RejectFile(bc7.Take(160).ToArray(),"truncated.dds","reject truncated BC7 block data");
        Buffer.BlockCopy(BitConverter.GetBytes(2),0,bc7,140,4);
        RejectFile(bc7,"array.dds","reject a DDS texture array");
    }

    static void Files(){
        // 32 bit with alpha: orientation, colours and the built-in hotspot
        Func<int,int,uint> argb=(x,y)=>ArrowAt(x,y)?(x==4&&y==3?0xFFFF0000u:0xFF0000FFu):0u;
        var cur=CursorArt.Load(Save("alpha.cur",Icon(2,new Entry(32,32,4,3,Dib(32,32,32,argb,(x,y)=>false)))),CursorRole.Pointer);
        var p=Pixels(cur.Bitmap);
        Check(cur.Bitmap.PixelWidth==32&&cur.Hotspot==new Point(4,3)&&cur.Bitmap.IsFrozen,"CUR DIB 32-bit: size and built-in hotspot");
        Check(p[(3*32+4)*4+2]==255&&p[(3*32+4)*4]==0&&p[(24*32+4)*4]==255&&A(p,32,0,0)==0&&A(p,32,31,31)==0,"CUR DIB 32-bit: bottom-up rows, colours and alpha");
        var legacy=CursorArt.Load(Save("legacy.cur",Icon(2,new Entry(32,32,7,9,Dib(32,32,32,(x,y)=>0x0000FF00u,(x,y)=>!ArrowAt(x,y))))),CursorRole.Pointer);
        p=Pixels(legacy.Bitmap);
        Check(A(p,32,4,3)==255&&p[(3*32+4)*4+1]==255&&A(p,32,0,0)==0&&legacy.Hotspot==new Point(7,9),"32-bit without alpha uses the AND mask; hotspot honoured");
        foreach(int bits in new[]{24,8,4,1}){
            // white (index 1) arrow on a masked black background
            var image=CursorArt.Load(Save("d"+bits+".cur",Icon(2,new Entry(32,32,4,3,Dib(32,32,bits,(x,y)=>ArrowAt(x,y)?(bits==24?0xFFFFFFu:1u):0u,(x,y)=>!ArrowAt(x,y))))),CursorRole.Pointer);
            var q=Pixels(image.Bitmap);bool exact=true;
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)exact&=A(q,32,x,y)==(ArrowAt(x,y)?255:0)&&(!ArrowAt(x,y)||q[(y*32+x)*4]==255&&q[(y*32+x)*4+2]==255);
            Check(exact&&image.Hotspot==new Point(4,3),"CUR DIB "+bits+"-bit with AND mask decodes exactly");
        }
        var png=Image(48,48,ArrowAt);
        var pngCur=CursorArt.Load(Save("png.cur",Icon(2,new Entry(48,48,11,13,Png(png)))),CursorRole.Pointer);
        Check(pngCur.Bitmap.PixelWidth==48&&pngCur.Hotspot==new Point(11,13)&&Pixels(pngCur.Bitmap).SequenceEqual(Pixels(png)),"CUR with a PNG entry: pixels and hotspot");
        var several=Icon(2,new Entry(16,16,1,1,Dib(16,16,32,(x,y)=>0xFFFFFFFFu,(x,y)=>false)),new Entry(48,48,5,6,Dib(48,48,8,(x,y)=>1u,(x,y)=>false)),
            new Entry(48,48,8,9,Png(png)),new Entry(32,32,2,2,Dib(32,32,32,argb,(x,y)=>false)));
        var best=CursorArt.Load(Save("many.cur",several),CursorRole.Pointer);
        Check(best.Bitmap.PixelWidth==48&&best.Hotspot==new Point(8,9),"largest and deepest entry wins");
        var broken=CursorArt.Load(Save("fallback.cur",Icon(2,new Entry(64,64,0,0,Dib(64,64,32,(x,y)=>0xFFFFFFFFu,(x,y)=>false).Take(200).ToArray()),new Entry(32,32,4,3,Dib(32,32,32,argb,(x,y)=>false)))),CursorRole.Pointer);
        Check(broken.Bitmap.PixelWidth==32,"a damaged entry falls back to the next one");
        var ico=CursorArt.Load(Save("arrow.ico",Icon(1,new Entry(32,32,0,0,Dib(32,32,32,argb,(x,y)=>false)))),CursorRole.Pointer);
        Check(ico.Hotspot==new Point(4,3),"ICO gets an automatic hotspot");

        var first=Icon(2,new Entry(32,32,4,3,Dib(32,32,32,argb,(x,y)=>false)));
        var second=Icon(2,new Entry(48,48,9,9,Png(png)));
        var ani=CursorArt.Load(Save("two.ani",Ani(null,first,second)),CursorRole.Pointer);
        Check(ani.Bitmap.PixelWidth==32&&ani.Hotspot==new Point(4,3),"ANI loads the first frame with its hotspot");
        var sequenced=CursorArt.Load(Save("seq.ani",Ani(new[]{1,0},first,second)),CursorRole.Pointer);
        Check(sequenced.Bitmap.PixelWidth==48&&sequenced.Hotspot==new Point(9,9),"ANI follows the sequence chunk for the first frame");

        var centre=Icon(2,new Entry(32,32,16,16,Dib(32,32,32,(x,y)=>BlockAt(x,y)?0xFF102030u:0u,(x,y)=>false)));
        var panCentre=CursorArt.AutoHotspot(Image(32,32,BlockAt),CursorRole.Pan);
        Check(CursorArt.Load(Save("size.cur",centre),CursorRole.Pan).Hotspot==panCentre,"pan: centre the art on the beam");
        Check(CursorArt.Load(Save("size.cur",centre),CursorRole.Pointer).Hotspot==new Point(16,16),"pointer keeps the built-in hotspot");
        var corner=Icon(2,new Entry(32,32,6,7,Dib(32,32,32,(x,y)=>BlockAt(x,y)?0xFF102030u:0u,(x,y)=>false)));
        Check(CursorArt.Load(Save("corner.cur",corner),CursorRole.Pan).Hotspot==panCentre,"pan: a Windows cursor and the same manually imported file use the artwork centre");

        var arrowPng=Save("arrow.png",Png(Image(32,32,ArrowAt)));
        Check(CursorArt.Load(arrowPng,CursorRole.Pointer).Hotspot==new Point(4,3),"PNG pointer hotspot is the upper-left tip");
        Check(CursorArt.Load(Save("hand.png",Png(Image(32,32,HandAt))),CursorRole.Link).Hotspot==new Point(13,2),"PNG link hotspot is the middle of the fingertip");
        Check(CursorArt.Load(Save("block.png",Png(Image(32,32,BlockAt))),CursorRole.Pan).Hotspot==panCentre,"PNG pan hotspot is the centre of the art");
        Check(CursorArt.AutoHotspot(Image(20,20,(x,y)=>y>=4&&(x>=2&&x<4||x>=10&&x<16)),CursorRole.Link)==new Point(13,4),"link hotspot picks the widest topmost run");
        var misnamed=Save("really-a-png.cur",Png(Image(32,32,ArrowAt)));
        Check(CursorArt.Load(misnamed,CursorRole.Pointer).Bitmap.PixelWidth==32,"content, not the extension, decides the format");
    }

    static void Composition(){
        var arrow=new CursorImage{Bitmap=Image(32,32,ArrowAt),Hotspot=new Point(4,3)};
        var out100=CursorArt.Compose(arrow,CursorRole.Pointer,100);var p=Pixels(out100);var box=Box(p,64,128);
        Check(out100.PixelWidth==64&&out100.PixelHeight==64&&Near(p,64,0,0,1)&&box.X==0&&box.Y==0&&box.Height==Box(Pixels(arrow.Bitmap),32,128).Height,"compose pointer keeps the original height "+box.Height);
        var half=Box(Pixels(CursorArt.Compose(arrow,CursorRole.Pointer,50)),64,128);
        Check(half.X<=1&&half.Y<=1&&Math.Abs(half.Height-box.Height/2.0)<=2,"compose pointer at 50 percent: height "+half.Height);
        var hand=new CursorImage{Bitmap=Image(32,32,HandAt),Hotspot=new Point(13,2)};
        var composed=CursorArt.Compose(hand,CursorRole.Link,100);p=Pixels(composed);box=Box(p,64,128);
        Point spot=CursorArt.AutoHotspot(composed,CursorRole.Link);
        Check(Near(p,64,16,0,1)&&spot.Y==0&&Math.Abs(spot.X-16)<=1&&box.Height==Box(Pixels(hand.Bitmap),32,128).Height,"compose link keeps the original height "+box.Height+" and fingertip "+spot);
        // a fingertip far to the right: the art shrinks until the part left of it fits in 16 pixels
        var lefty=new CursorImage{Bitmap=Image(40,20,(x,y)=>(x>=30&&x<34)||y>=8&&x<34),Hotspot=new Point(32,0)};
        p=Pixels(CursorArt.Compose(lefty,CursorRole.Link,100));box=Box(p,64,128);
        Check(box.X<=1&&box.Y==0&&box.X+box.Width<=19&&Near(p,64,16,0,1)&&CursorArt.ClippedFraction(lefty,CursorRole.Link)==0,"compose link keeps at most 16 px left of the hotspot: "+box.Width+"x"+box.Height);
        var pan=new CursorImage{Bitmap=Image(32,32,BlockAt)};
        pan.Hotspot=CursorArt.AutoHotspot(pan.Bitmap,CursorRole.Pan);
        box=Box(Pixels(CursorArt.Compose(pan,CursorRole.Pan,100)),64,128);
        Check(Math.Abs(box.X+box.Width/2.0-20)<=1&&Math.Abs(box.Y+box.Height/2.0-20)<=1&&box.Height==Box(Pixels(pan.Bitmap),32,128).Height,
            "compose pan keeps the art at its original size and in the middle of the beam sprite");
        Check(CursorArt.UpgradePanHotspot(pan.Bitmap,new Point(5,6))==pan.Hotspot&&CursorArt.UpgradePanHotspot(pan.Bitmap,new Point(6,7))==new Point(6,7),
            "legacy automatic pan hotspots are centred and manually chosen points survive");
        var wide=new CursorImage{Bitmap=Image(200,40,(x,y)=>x<200&&y<40),Hotspot=new Point(0,0)};
        p=Pixels(CursorArt.Compose(wide,CursorRole.Pointer,100));box=Box(p,64,128);
        Check(box.X==0&&box.Y==0&&box.Width>=63&&box.Height>=12&&box.Height<=14,"compose limits a wide image to the canvas: "+box.Width+"x"+box.Height);
        var big=new CursorImage{Bitmap=Image(1024,1024,(x,y)=>x<=y*0.6),Hotspot=new Point(0,0)};
        box=Box(Pixels(CursorArt.Compose(big,CursorRole.Pointer,100)),64,128);
        Check(box.X==0&&Math.Abs(box.Height-59)<=1,"compose shrinks a 1024 px source: "+box.Width+"x"+box.Height);
        var stock=CursorArt.RenderStock("classic",CursorRole.Pointer,"white",100);
        p=Pixels(CursorArt.Compose(new CursorImage{Bitmap=stock,Hotspot=new Point(0,0)},CursorRole.Pointer,100));
        Check(Near(p,64,0,0,1)&&Math.Abs(Box(p,64,128).Height-Box(Pixels(stock),64,128).Height)<=2,"composing stock art keeps its placement");
        var inside=new CursorImage{Bitmap=Image(32,32,BlockAt),Hotspot=new Point(15,14)};
        box=Box(Pixels(CursorArt.Compose(inside,CursorRole.Pointer,100)),64,128);
        Check(box.X==0&&box.Y==0&&box.Width<64,"art left of and above the hotspot is cut by the canvas");
        Check(CursorArt.ClippedFraction(arrow,CursorRole.Pointer)==0&&CursorArt.ClippedFraction(pan,CursorRole.Pan)==0,"no clipping with a corner hotspot");
        Check(Math.Abs(CursorArt.ClippedFraction(inside,CursorRole.Pointer)-0.75)<1e-9&&CursorArt.ClippedFraction(inside,CursorRole.Pan)==0,"pan keeps the art on both sides of its centre");
        Check(Math.Abs(CursorArt.ClippedFraction(inside,CursorRole.Link)-0.5)<1e-9,"link only loses what is above the hotspot (50 percent)");
        {var small=Image(60,60,(x,y)=>x>=10&&x<50&&y>=10&&y<50);
         Check(CursorArt.ClippedFraction(new CursorImage{Bitmap=small,Hotspot=new Point(12,12)},CursorRole.Pointer)>0,"a click point a few pixels inside a small cursor stays where it was set");
         var square=Image(240,240,(x,y)=>x>=20&&x<220&&y>=20&&y<220);
         var shallow=new CursorImage{Bitmap=square,Hotspot=new Point(22,22)};
         var kept=Pixels(CursorArt.Compose(shallow,CursorRole.Pointer,100));
         Check(CursorArt.ClippedFraction(shallow,CursorRole.Pointer)==0&&Box(kept,64,128).Width>=56&&Near(kept,64,0,0,1),"a click point just inside the outline keeps the whole tip");
         Check(CursorArt.ClippedFraction(new CursorImage{Bitmap=square,Hotspot=new Point(120,120)},CursorRole.Pointer)>0.4,"a click point deep inside the art is still honoured");}
        Check(CursorArt.ClippedFraction(new CursorImage{Bitmap=inside.Bitmap,Hotspot=new Point(32,32)},CursorRole.Pointer)==1,"hotspot past the art clips everything");
        Reject(()=>CursorArt.Compose(new CursorImage{Bitmap=Image(8,8,(x,y)=>false),Hotspot=new Point(0,0)},CursorRole.Pointer,100),"reject composing a transparent image");
        Reject(()=>CursorArt.Compose(new CursorImage{Bitmap=inside.Bitmap,Hotspot=new Point(31,31)},CursorRole.Pointer,100),"reject a click point that would leave an invisible cursor");
        {var square=Image(60,60,(x,y)=>x>=10&&x<50&&y>=10&&y<50);var shallow=new CursorImage{Bitmap=square,Hotspot=new Point(12,12)};
         Check(Near(Pixels(CursorArt.Compose(shallow,CursorRole.Pointer,50)),64,0,0,1),"the size never moves the click point");}
        Reject(()=>CursorArt.Compose(arrow,CursorRole.Pointer,5),"reject compose size outside 10..100");
        Reject(()=>CursorArt.Compose(new CursorImage{Bitmap=arrow.Bitmap,Hotspot=new Point(99,0)},CursorRole.Pointer,100),"reject a hotspot outside the image");
    }

    static void BadInput(){
        try{CursorArt.Load(Path.Combine(temp,"missing.cur"),CursorRole.Pointer);throw new Exception("missing file");}catch(IOException){Check(true,"reject a missing file");}
        var good=Icon(2,new Entry(32,32,0,0,Dib(32,32,32,(x,y)=>0xFFFFFFFFu,(x,y)=>false)));
        string locked=Save("locked.cur",good);
        using(new FileStream(locked,FileMode.Open,FileAccess.Read,FileShare.None)){
            try{CursorArt.Load(locked,CursorRole.Pointer);throw new Exception("locked file");}
            catch(IOException e){Check(e.Message=="Не удалось прочитать файл курсора.","a file locked by another program gives a Russian IOException");}
        }
        RejectFile(new byte[0],"empty.cur","reject an empty file");
        RejectFile(Enumerable.Range(0,5000).Select(i=>(byte)(i*31+7)).ToArray(),"noise.png","reject random bytes");
        var exe=new byte[600];exe[0]=(byte)'M';exe[1]=(byte)'Z';
        RejectFile(exe,"program.cur","reject an executable renamed to .cur");
        var png=Png(Image(32,32,ArrowAt));
        RejectFile(png.Take(40).ToArray(),"short.png","reject a truncated PNG");
        RejectFile(good.Take(30).ToArray(),"short.cur","reject a truncated CUR");
        var offset=(byte[])good.Clone();Buffer.BlockCopy(BitConverter.GetBytes(int.MaxValue),0,offset,18,4);
        RejectFile(offset,"offset.cur","reject an entry pointing outside the file");
        var count=(byte[])good.Clone();count[4]=255;count[5]=255;
        RejectFile(count,"count.cur","reject an absurd entry count");
        var header=(byte[])good.Clone();Buffer.BlockCopy(BitConverter.GetBytes(-5),0,header,22+8,4);
        RejectFile(header,"height.cur","reject a negative bitmap height");
        RejectFile(Png(Image(1025,4,(x,y)=>true)),"wide.png","reject a PNG wider than 1024 px");
        RejectFile(Icon(2,new Entry(256,256,0,0,Png(Image(4,1100,(x,y)=>true)))),"tall.cur","reject an oversized PNG entry");
        var huge=new byte[4*1024*1024+1];Buffer.BlockCopy(png,0,huge,0,png.Length);
        RejectFile(huge,"huge.png","reject files over 4 MB");
        RejectFile(Png(Image(16,16,(x,y)=>false)),"clear.png","reject a fully transparent image");
        RejectFile(Ani(null),"noframes.ani","reject an ANI without frames");
        var ani=Ani(null,good);
        RejectFile(ani.Take(ani.Length/2).ToArray(),"cut.ani","reject a truncated ANI");
        RejectFile(Ani(null,new byte[64]),"rawframe.ani","reject an ANI frame that is not an icon");
        // mutated headers must never escape as anything but IOException
        var random=new Random(7);int rejected=0,loaded=0;
        foreach(var source in new[]{good,ani,png})for(int i=0;i<250;i++){
            var data=(byte[])source.Clone();
            for(int j=0;j<1+i%4;j++)data[random.Next(Math.Min(data.Length,i%2==0?96:data.Length))]=(byte)random.Next(256);
            try{CursorArt.Load(Save("fuzz.bin",data),CursorRole.Pointer);loaded++;}catch(IOException){rejected++;}
        }
        Check(rejected+loaded==750,"750 mutated files: "+loaded+" loaded, "+rejected+" rejected with IOException, nothing else thrown");
    }

    static void Windows(){
        var scheme=CursorArt.WindowsSchemeFiles();
        Check(scheme.Values.All(f=>File.Exists(f)&&(f.EndsWith(".cur",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".ani",StringComparison.OrdinalIgnoreCase))),"Windows scheme lists only existing .cur/.ani files ("+scheme.Count+")");
        var files=new List<KeyValuePair<CursorRole,string>>(scheme);
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Cursors");
        foreach(var pair in new[]{new{R=CursorRole.Pointer,N="aero_arrow.cur"},new{R=CursorRole.Link,N="aero_link.cur"},new{R=CursorRole.Pan,N="aero_move.cur"}})
            if(File.Exists(Path.Combine(dir,pair.N)))files.Add(new KeyValuePair<CursorRole,string>(pair.R,Path.Combine(dir,pair.N)));
        foreach(var file in files){
            long length=new FileInfo(file.Value).Length;DateTime stamp=File.GetLastWriteTimeUtc(file.Value);
            var cursor=CursorArt.Load(file.Value,file.Key);
            var composed=CursorArt.Compose(cursor,file.Key,100);var p=Pixels(composed);var box=Box(p,64,128);
            double clipped=CursorArt.ClippedFraction(cursor,file.Key);
            bool clickOk=file.Key==CursorRole.Pan?Math.Abs(box.X+box.Width/2.0-20)<=2&&Math.Abs(box.Y+box.Height/2.0-20)<=2:
                Near(p,64,(int)CursorArt.GameHotspot(file.Key).X,0,3);
            Check(clickOk&&clipped<0.12&&new FileInfo(file.Value).Length==length&&File.GetLastWriteTimeUtc(file.Value)==stamp,
                file.Key+" "+Path.GetFileName(file.Value)+": "+cursor.Bitmap.PixelWidth+"px, hotspot "+cursor.Hotspot+", composed "+box.Width+"x"+box.Height+", clipped "+clipped.ToString("0.000"));
        }
        if(Directory.Exists(dir)){
            int total=0;var failed=new List<string>();
            foreach(string file in Directory.GetFiles(dir).Where(f=>new[]{".cur",".ani"}.Contains(Path.GetExtension(f).ToLowerInvariant()))){
                if(new FileInfo(file).Length>4*1024*1024)continue;
                total++;
                try{CursorArt.ToDds(CursorArt.Compose(CursorArt.Load(file,CursorRole.Pointer),CursorRole.Pointer,100));}
                catch(Exception e){failed.Add(Path.GetFileName(file)+": "+e.Message);}
            }
            foreach(string f in failed.Take(10))Console.WriteLine("     failed "+f);
            Check(failed.Count==0,"all "+total+" system cursors in Windows\\Cursors load and compose");
        }
    }

    [STAThread]
    public static int Main(string[] args){
        string root=Path.GetFullPath(args.Length>0?args[0]:".");
        temp=Path.Combine(root,"build","cursor-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try{
            CursorRegression();Contract();Stock();Dds(root);Files();Composition();BadInput();Windows();
            Console.WriteLine("Cursor tests passed: "+checks+" checks");return 0;
        }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
        finally{Directory.Delete(temp,true);}
    }
}
