using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace FortsSetup {
    // Separate from the installer backup and from 1.x preferences. Profiles
    // contain only choices, artwork and click points, never a game directory.
    internal sealed class StudioStore {
        readonly string dir;
        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        public sealed class Data {
            public string Theme="auto";
            public List<string> Stars=new List<string>();
            public List<string> Log=new List<string>();
        }
        internal Data State=new Data();
        string FileName {get{return Path.Combine(dir,"studio.json");}}
        StudioStore(string path){
            dir=path;
            try{if(File.Exists(FileName)&&new FileInfo(FileName).Length<524288){
                Data d=json.Deserialize<Data>(File.ReadAllText(FileName));
                if(d!=null&&d.Stars!=null&&d.Log!=null)State=d;
            }}catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex);}
        }
        internal static StudioStore Open(Preferences p){
            return new StudioStore(Path.Combine(p==null?Path.Combine(Path.GetTempPath(),"FortsSetupTest-"+System.Diagnostics.Process.GetCurrentProcess().Id):p.root,"Studio"));
        }
        internal void Save(){
            Directory.CreateDirectory(dir);
            Preferences.AtomicWrite(FileName,Encoding.UTF8.GetBytes(json.Serialize(State)));
        }
        internal void Record(string action){
            State.Log.Insert(0,DateTime.Now.ToString("dd.MM.yyyy   HH:mm")+"    ·    "+action);
            State.Log=State.Log.Take(25).ToList();
            try{Save();}catch(Exception e){System.Diagnostics.Trace.WriteLine(e);}
        }
        internal string[] Names(){
            if(!Directory.Exists(dir))return new string[0];
            return Directory.GetFiles(dir,"*.fortsprofile").OrderByDescending(File.GetLastWriteTimeUtc).Select(Path.GetFileNameWithoutExtension).ToArray();
        }
        internal string PathFor(string name){
            name=(name??"").Trim();
            if(name.Length<1||name.Length>60||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.EndsWith(".")||Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase))throw new IOException("Invalid profile name");
            return Engine.SafePath(dir,name+".fortsprofile");
        }
        static readonly Regex Asset=new Regex(@"\A(?:settings\.json|[A-F0-9]{64}\.(?:dds|png))\z");
        internal void Export(string file,Options options){
            string temp=Path.Combine(Path.GetTempPath(),"FortsExport-"+Guid.NewGuid().ToString("N"));
            try{
                if(!new Preferences(temp).Save(new SavedPreferences{Selection=options}))throw new IOException("Profile save failed");
                using(var data=new MemoryStream()){
                    using(var archive=new ZipArchive(data,ZipArchiveMode.Create,true))
                    foreach(var source in Directory.GetFiles(temp))archive.CreateEntryFromFile(source,Path.GetFileName(source),CompressionLevel.Fastest);
                    Preferences.AtomicWrite(file,data.ToArray());
                }
            }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
        }
        internal Options Import(string file){
            if(new FileInfo(file).Length>64*1024*1024)throw new InvalidDataException();
            string temp=Path.Combine(Path.GetTempPath(),"FortsImport-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try{
                using(var zip=ZipFile.OpenRead(file)){
                    if(zip.Entries.Count>6)throw new InvalidDataException();
                    foreach(var entry in zip.Entries){
                        if(!Asset.IsMatch(entry.FullName))throw new InvalidDataException();
                        long limit=entry.Name=="settings.json"?524288:entry.Name.EndsWith(".png")?Preferences.MaxCursorPng:128+2048*2048*4;
                        if(entry.Length>limit)throw new InvalidDataException();
                        string target=Engine.SafePath(temp,entry.FullName);
                        using(var output=File.Open(target,FileMode.CreateNew,FileAccess.Write))
                        using(var input=entry.Open()){
                            var bytes=new byte[32768];int n;
                            while((n=input.Read(bytes,0,bytes.Length))>0){if(output.Length+n>limit)throw new InvalidDataException();output.Write(bytes,0,n);}
                        }
                        if(entry.Name!="settings.json"&&Engine.Hash(target)!=Path.GetFileNameWithoutExtension(target))throw new InvalidDataException();
                    }
                }
                var saved=new Preferences(temp).Load();
                if(saved==null||saved.MenuImage!=null&&saved.Selection.MenuBackground==null||saved.ScreensImage!=null&&saved.Selection.ScreensBackground==null||
                    saved.CursorImages!=null&&saved.CursorImages.Count!=(saved.Selection.CursorSources==null?0:saved.Selection.CursorSources.Count))throw new InvalidDataException();
                var selection=saved.Selection;
                if(selection.Crosshair!=null&&!Regex.IsMatch(selection.Crosshair,@"\A[a-z0-9_]{1,60}\z"))throw new InvalidDataException();
                if(selection.Cursor=="custom"&&selection.CursorSources==null)throw new InvalidDataException();
                if(selection.CursorSources!=null)foreach(var source in selection.CursorSources.Values){
                    var data=source.Png;
                    if(data.Length<24)throw new InvalidDataException();
                    for(int i=16;i<=20;i+=4)if(data[i]!=0||data[i+1]!=0||data[i+2]*256+data[i+3]>1024)throw new InvalidDataException();
                    using(var mem=new MemoryStream(data))System.Windows.Media.Imaging.BitmapFrame.Create(mem,System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                }
                return selection;
            }finally{Directory.Delete(temp,true);}
        }
    }
}
