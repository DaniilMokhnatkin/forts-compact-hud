using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace FortsSetup {
    // A custom cursor role: SHA-256 name of its PNG sidecar and the hotspot picked for it.
    public sealed class SavedCursor {
        public string Image;
        public double HotX, HotY;
        public bool CenteredPan;
    }
    public sealed class SavedPreferences {
        public int Schema=1;
        public string Language="ru",GamePath,Page="HudPage",MenuImage,ScreensImage;
        public Dictionary<string,SavedCursor> CursorImages;
        public Options Selection;
    }
    // This directory is outside Native/<package hash>, so replacing the EXE keeps it.
    public sealed class Preferences {
        internal readonly string root;
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=512*1024};
        public Preferences(string directory){root=Path.GetFullPath(directory);}
        public static Preferences Default(){return new Preferences(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FortsSetup","Preferences"));}
        string ImageFile(string hash,string extension=".dds"){if(hash==null||!Regex.IsMatch(hash,@"\A[A-F0-9]{64}\z"))throw new InvalidDataException("Invalid image reference");return Path.Combine(root,hash+extension);}
        static string ContentHash(byte[] data){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");}
        string SaveImage(byte[] data){
            if(data==null)return null;Engine.ValidateBackground(data);
            string hash=ContentHash(data);
            string file=ImageFile(hash);if(!File.Exists(file))AtomicWrite(file,data);return hash;
        }
        // A decoded 1024 × 1024 BGRA image can need slightly more than 4 MiB as a PNG.
        public const int MaxCursorPng=5*1024*1024;
        static readonly byte[] PngSignature={0x89,0x50,0x4E,0x47,0x0D,0x0A,0x1A,0x0A};
        static bool IsCursorPng(byte[] data){return data!=null&&data.Length>PngSignature.Length&&data.Length<=MaxCursorPng&&data.Take(PngSignature.Length).SequenceEqual(PngSignature);}
        // JSON has no NaN or infinity; one of them would make the whole profile unreadable.
        static double Finite(double value){return Double.IsNaN(value)||Double.IsInfinity(value)?0:value;}
        // Roles that are not a PNG within the size cap are left out; the rest of the profile is still saved.
        Dictionary<string,SavedCursor> SaveCursors(Dictionary<string,CursorSource> sources){
            var saved=new Dictionary<string,SavedCursor>();
            if(sources!=null)foreach(var p in sources){
                if(!Engine.CursorNames.Contains(p.Key)||p.Value==null||!IsCursorPng(p.Value.Png))continue;
                string hash=ContentHash(p.Value.Png),file=ImageFile(hash,".png");
                // Replaces a damaged sidecar as well as writing a missing one.
                if(!File.Exists(file)||new FileInfo(file).Length!=p.Value.Png.Length||ContentHash(File.ReadAllBytes(file))!=hash)AtomicWrite(file,p.Value.Png);
                saved[p.Key]=new SavedCursor{Image=hash,HotX=Finite(p.Value.HotX),HotY=Finite(p.Value.HotY),CenteredPan=p.Value.CenteredPan};
            }
            return saved.Count>0?saved:null;
        }
        Dictionary<string,CursorSource> LoadCursors(Dictionary<string,SavedCursor> saved){
            var sources=new Dictionary<string,CursorSource>();
            if(saved!=null)foreach(var p in saved){
                if(!Engine.CursorNames.Contains(p.Key)||p.Value==null)continue;
                try{
                    string file=ImageFile(p.Value.Image,".png");if(new FileInfo(file).Length>MaxCursorPng)continue;
                    byte[] data=File.ReadAllBytes(file);if(!IsCursorPng(data)||ContentHash(data)!=p.Value.Image)continue;
                    sources[p.Key]=new CursorSource{Png=data,HotX=Finite(p.Value.HotX),HotY=Finite(p.Value.HotY),CenteredPan=p.Value.CenteredPan};
                }catch(Exception e){System.Diagnostics.Trace.WriteLine("Load cursor image: "+e.Message);}
            }
            return sources.Count>0?sources:null;
        }
        internal static void AtomicWrite(string file,byte[] data){
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllBytes(temp,data);if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
        byte[] LoadImage(string hash){
            try{string file=ImageFile(hash);if(new FileInfo(file).Length>128+2048*2048*4)return null;byte[] data=File.ReadAllBytes(file);Engine.ValidateBackground(data);return data;}catch{return null;}
        }
        static byte[] Crop(byte[] source,ref int[] frame){
            if(source==null){frame=null;return null;}
            try{return frame==null?source:BackgroundImage.Crop(source,new System.Windows.Int32Rect(frame[0],frame[1],frame[2],frame[3]));}catch{frame=null;return source;}
        }
        public bool Save(SavedPreferences state){
            try{
                Directory.CreateDirectory(root);var o=state.Selection;
                var metadata=new SavedPreferences{Language=state.Language,GamePath=state.GamePath,Page=state.Page,
                    MenuImage=SaveImage(o.MenuBackgroundSource??o.MenuBackground),ScreensImage=SaveImage(o.ScreensBackgroundSource??o.ScreensBackground),
                    CursorImages=SaveCursors(o.CursorSources),
                    Selection=new Options{Hud=o.Hud,ClickThrough=o.ClickThrough,Layout=o.Layout,Skin=o.Skin,Crosshair=o.Crosshair,
                        CrosshairChoice=o.CrosshairChoice,ColorChoice=o.ColorChoice,Color=o.Color,Size=o.Size,SkipIntro=o.SkipIntro,
                        Customization=o.Customization,Timers=o.Timers,Icons=o.Icons,IconSizes=o.IconSizes,BackgroundLogo=o.BackgroundLogo,MenuCrop=o.MenuCrop,ScreensCrop=o.ScreensCrop,
                        // "original" is a one-off action and is never kept as a pending choice.
                        Cursor=Engine.IsCursorId(o.Cursor)?o.Cursor:null,CursorColor=o.CursorColor,CursorSize=o.CursorSize,
                        CursorChoice=Engine.IsCursorId(o.CursorChoice)?o.CursorChoice:null,CursorColorChosen=o.CursorColorChosen}};
                AtomicWrite(Path.Combine(root,"settings.json"),Encoding.UTF8.GetBytes(json.Serialize(metadata)));return true;
            }catch(Exception e){System.Diagnostics.Trace.WriteLine("Save preferences: "+e.Message);return false;}
        }
        public SavedPreferences Load(){
            try{
                string file=Path.Combine(root,"settings.json");if(new FileInfo(file).Length>512*1024)return null;
                var state=json.Deserialize<SavedPreferences>(File.ReadAllText(file));if(state==null||state.Schema!=1||state.Selection==null)return null;
                var o=state.Selection;
                if(!Engine.LayoutIds.Contains(o.Layout))o.Layout="compact";
                if(!Engine.SkinIds.Contains(o.Skin))o.Skin="dlc3";
                if(!Engine.Colors.ContainsKey(o.Color??""))o.Color="white";
                if(!Engine.Colors.ContainsKey(o.ColorChoice??""))o.ColorChoice=o.Color;
                o.Size=Math.Max(50,Math.Min(200,o.Size/5*5));o.RestoreBackground=false;
                o.Timers=(o.Timers??new Dictionary<string,int>()).Where(v=>TimerScreens.Files.ContainsKey(v.Key)&&TimerScreens.Valid(v.Value)).ToDictionary(v=>v.Key,v=>v.Value);
                o.Icons=(o.Icons??new Dictionary<string,int>()).Where(v=>Engine.IconIds.Contains(v.Key)&&v.Value>=0&&v.Value<=100).ToDictionary(v=>v.Key,v=>v.Value);
                o.IconSizes=(o.IconSizes??new Dictionary<string,int>()).Where(v=>Engine.IconIds.Contains(v.Key)&&v.Value>=10&&v.Value<=100).ToDictionary(v=>v.Key,v=>v.Value);
                if(o.Customization!=null)try{o.Customization.Validate();}catch{o.Customization=null;}
                o.MenuBackgroundSource=LoadImage(state.MenuImage);o.ScreensBackgroundSource=LoadImage(state.ScreensImage);
                o.MenuBackground=Crop(o.MenuBackgroundSource,ref o.MenuCrop);o.ScreensBackground=Crop(o.ScreensBackgroundSource,ref o.ScreensCrop);
                if(!Engine.IsCursorId(o.Cursor))o.Cursor=null;
                if(!Engine.IsCursorId(o.CursorChoice))o.CursorChoice=null;
                if(!Engine.CursorColors.Contains(o.CursorColor))o.CursorColor="black";
                o.CursorSize=Math.Max(Engine.MinCursorSize,Math.Min(100,o.CursorSize/5*5));
                // Textures are rendered again from the selection; only the custom artwork is stored.
                o.CursorTextures=null;o.CursorSources=LoadCursors(state.CursorImages);
                if(state.Language!="en")state.Language="ru";
                if(!new[]{"HudPage","CrossPage","CursorPage","IconsPage","BackgroundPage","AboutPage"}.Contains(state.Page))state.Page="HudPage";
                return state;
            }catch{return null;}
        }
    }
}
