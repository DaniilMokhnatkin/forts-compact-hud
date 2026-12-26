using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using FortsSetup;

static class EngineTests {
    static int checks;
    static void Check(bool value, string text) { if (!value) throw new Exception(text); Console.WriteLine("PASS " + text); checks++; }
    static void Reject(Action action, string text) { try { action(); } catch { Check(true, text); return; } throw new Exception(text); }
    static Dictionary<string,string> Snapshot(string path) { return Directory.GetFiles(path,"*",SearchOption.AllDirectories).Where(p => !p.Contains(Engine.BackupName)).ToDictionary(p => p.Substring(path.Length), Engine.Hash); }
    static bool Same(Dictionary<string,string> a, Dictionary<string,string> b) { return a.Count==b.Count && a.All(p => b.ContainsKey(p.Key) && b[p.Key]==p.Value); }
    // A 64x64 uncompressed BGRA texture filled with one byte, so every test set is recognisable.
    static byte[] CursorDds(byte fill) {
        var data=new byte[128+64*64*4];
        using(var w=new BinaryWriter(new MemoryStream(data))){
            w.Write(0x20534444);w.Write(124);w.Write(0x100F);w.Write(64);w.Write(64);w.Write(256);
            w.BaseStream.Position=76;w.Write(32);w.Write(0x41);w.Write(0);w.Write(32);
            w.Write(0x00FF0000);w.Write(0x0000FF00);w.Write(0x000000FF);w.Write(unchecked((int)0xFF000000));w.Write(0x1000);
        }
        for(int i=128;i<data.Length;i++)data[i]=fill;
        return data;
    }
    // roles: n = mouse_normal, l = mouse_link, p = mouse_pan.
    static Options CursorSet(string id,string roles,byte fill) {
        var o=new Options{Cursor=id,CursorColor="pink",CursorSize=70,CursorTextures=new Dictionary<string,byte[]>()};
        foreach(char role in roles){int index="nlp".IndexOf(role);o.CursorTextures[Engine.CursorNames[index]]=CursorDds((byte)(fill+index));}
        return o;
    }
    static void TimerChecks(string root) {
        string game=Path.Combine(root,"build","timer-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(game,@"data\ui\screens"));
        try {
            File.WriteAllText(Path.Combine(game,"Forts.exe"),"timer fixture");
            var engine=new Engine(Path.Combine(root,"setup"));
            var options=new Options();
            const string layout="Control = { Position = { 2, 1, }, Size = { 12, 12, },";
            string cost="Root = { Name = \"Time\", "+layout+" Children = {{ Name = \"TimeCost\", Size = 8.000, "+layout+" }}}}}";
            string aim="Root = { Name = \"reload_timer\", Size = 10.000, "+layout+" Children = {{ Name = \"reload_timer_icon\", "+layout+" }}}}}";
            string mouse=Path.Combine(game,TimerScreens.Files["reload_timer"][0]);
            string[] previews=TimerScreens.Files["build_timer"].Select(f=>Path.Combine(game,f)).ToArray();
            options.Timers["reload_timer"]=100;
            engine.Install(game,options,null);
            Check(!File.Exists(mouse),"defaults do not create missing timer files on older versions");
            options.Timers["reload_timer"]=0;
            Reject(()=>engine.Install(game,options,null),"missing timer layout is reported");
            File.WriteAllText(mouse,aim);
            foreach(string path in previews)File.WriteAllText(path,cost);
            var original=Snapshot(game);
            options.Timers["build_timer"]=125;
            engine.Install(game,options,null);
            var status=engine.Status(game);
            Check(status.Timers["reload_timer"]==0&&status.Timers["build_timer"]==125&&File.ReadAllText(mouse).Contains("Visible = false")
                &&previews.All(p=>File.ReadAllText(p).Contains("Size = 10,")&&File.ReadAllText(p).Contains("Size = { 15, 15,")),"hide cooldown and scale all time previews independently");
            var once=Snapshot(game);
            engine.Install(game,options,null);
            Check(Same(once,Snapshot(game)),"reinstalling does not compound timer scale");
            options.Timers.Remove("build_timer");
            options.Timers["reload_timer"]=75;
            engine.Install(game,options,null);
            Check(File.ReadAllText(mouse).Contains("Size = 7.5,")&&engine.Status(game).Timers["build_timer"]==125,"resizing one timer preserves the other");
            options.Timers["reload_timer"]=100;options.Timers["build_timer"]=100;
            engine.Install(game,options,null);
            Check(Same(original,Snapshot(game)),"100 percent restores every original timer file");
            options.Timers["reload_timer"]=155;
            Reject(()=>engine.Install(game,options,null),"reject invalid timer scales");
            options.Timers["reload_timer"]=0;options.Timers["build_timer"]=0;
            File.WriteAllText(previews[2],"Unknown");
            var unknown=Snapshot(game);
            Reject(()=>engine.Install(game,options,null),"reject unsupported timer layouts");
            Check(Same(unknown,Snapshot(game)),"unsupported layout leaves all files intact");
            File.WriteAllText(previews[2],cost);
            engine.Install(game,options,null);
            File.WriteAllText(mouse,"external edit");
            Reject(()=>engine.Install(game,options,null),"protect a changed timer file");
            Check(engine.Restore(game,null).Count==1&&File.ReadAllText(mouse)=="external edit"&&previews.All(p=>File.ReadAllText(p)==cost),"restore preserves external edits and restores other timers");
        } finally {Directory.Delete(game,true);}
    }
    static void CursorChecks(string root) {
        string game=Path.Combine(root,"build","native-cursor-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(game,@"data\ui\screens"));
        Directory.CreateDirectory(Path.Combine(game,@"data\ui\textures"));
        try {
            File.WriteAllText(Path.Combine(game,"Forts.exe"),"test fixture");
            foreach(string file in new[]{"hud.lua","transaction.lua"})File.Copy(Path.Combine(root,"original",file),Path.Combine(game,@"data\ui\screens",file));
            File.Copy(Path.Combine(root,@"original\uisprites.lua"),Path.Combine(game,@"data\ui\uisprites.lua"));
            foreach(string file in new[]{"mouse_target.dds","mouse_target_painted.dds"})File.Copy(Path.Combine(root,@"textures\vanilla",file),Path.Combine(game,@"data\ui\textures",file));
            foreach(string file in Engine.CursorNames)File.WriteAllText(Path.Combine(game,@"data\ui\textures",file),"vanilla "+file);
            var engine=new Engine(Path.Combine(root,"setup"));
            var initial=Snapshot(game);
            string backup=Path.Combine(game,Engine.BackupName),record=Path.Combine(backup,"cursor.json"),stateFile=Path.Combine(backup,"state.json");
            string hudFile=Path.Combine(game,@"data\ui\screens\hud.lua");
            var vanilla=Engine.CursorFiles.Select(file=>Engine.Hash(Path.Combine(game,file))).ToArray();
            Func<int,string> now=i=>Engine.Hash(Path.Combine(game,Engine.CursorFiles[i]));
            Func<string,int,string> art=(layout,i)=>Engine.Hash(engine.Payload(@"layouts\"+layout+@"\textures\"+Engine.CursorNames[i]));
            Func<Options,int,bool> custom=(set,i)=>File.ReadAllBytes(Path.Combine(game,Engine.CursorFiles[i])).SequenceEqual(set.CursorTextures[Engine.CursorNames[i]]);
            Func<Options,bool> whole=set=>Enumerable.Range(0,3).Where(i=>set.CursorTextures.ContainsKey(Engine.CursorNames[i])).All(i=>custom(set,i));
            Func<bool> allVanilla=()=>Enumerable.Range(0,3).All(i=>now(i)==vanilla[i]);

            Check(Engine.CursorFiles.SequenceEqual(new[]{@"data\ui\textures\mouse_normal.dds",@"data\ui\textures\mouse_link.dds",@"data\ui\textures\mouse_pan.dds"}),"cursor files are the game's three cursor textures");
            Engine.ValidateCursor(CursorDds(1));Engine.ValidateCursor(File.ReadAllBytes(engine.Payload(@"crosshairs\duo_cross\mouse_target.dds")));
            Check(true,"cursor validation accepts the BGRA header of the shipped crosshair textures");
            var small=CursorDds(1);BitConverter.GetBytes(32).CopyTo(small,12);BitConverter.GetBytes(128).CopyTo(small,16);
            var badMask=CursorDds(1);badMask[92]=1;
            foreach(var bad in new byte[][]{null,new byte[16],CursorDds(1).Take(16511).ToArray(),CursorDds(1).Concat(new byte[1]).ToArray(),small,badMask,File.ReadAllBytes(engine.Payload(@"crosshairs\cross\mouse_target.dds"))}){
                var texture=bad;Reject(()=>Engine.ValidateCursor(texture),"reject cursor texture of "+(texture==null?"nothing":texture.Length+" bytes")+" with a wrong layout");
            }
            Action<Action<Options>,string> invalid=(change,text)=>{var o=CursorSet("neon","nlp",10);change(o);Reject(()=>engine.Install(game,o,null),text);};
            invalid(o=>o.CursorTextures=null,"reject a cursor set without textures");
            invalid(o=>o.CursorTextures.Clear(),"reject an empty cursor set");
            invalid(o=>o.Cursor="Neon-1","reject a cursor id outside a-z and underscore");
            invalid(o=>o.Cursor="","reject an empty cursor id");
            invalid(o=>o.Cursor=new string('a',33),"reject a cursor id longer than 32 characters");
            invalid(o=>o.CursorTextures[@"..\mouse_normal.dds"]=CursorDds(1),"reject unknown cursor file names");
            invalid(o=>o.CursorTextures["mouse_pan.dds"]=new byte[16512],"reject a broken texture inside a set");
            invalid(o=>o.CursorColor="mauve","reject unknown cursor colours");
            foreach(int size in new[]{5,9,72,105}){int value=size;invalid(o=>o.CursorSize=value,"reject cursor size "+value);}
            Reject(()=>engine.Install(game,new Options(),null),"an empty selection is still rejected");
            Check(Same(initial,Snapshot(game))&&!Directory.Exists(backup),"invalid cursor choices write nothing");
            Check(engine.Status(game).Cursor==null&&!engine.Status(game).CursorInstalled&&engine.Status(game).CursorColor=="black"&&engine.Status(game).CursorSize==100,"a clean game reports no custom cursor");

            var neon=CursorSet("neon","nlp",10);
            neon.CursorSize=10;
            engine.Install(game,neon,null);
            var status=engine.Status(game);
            Check(whole(neon)&&status.Cursor=="neon"&&status.CursorColor=="pink"&&status.CursorSize==10&&status.CursorInstalled&&status.HasBackup&&File.Exists(record),"a cursor-only operation installs the set and records its 10 percent size");
            Check(Enumerable.Range(0,3).All(i=>Engine.Hash(Path.Combine(backup,Engine.CursorFiles[i]))==vanilla[i]),"original cursors are backed up before writing");
            engine.Install(game,neon,null);
            Check(whole(neon)&&Enumerable.Range(0,3).All(i=>Engine.Hash(Path.Combine(backup,Engine.CursorFiles[i]))==vanilla[i]),"reinstalling a set keeps the original backup");
            engine.Install(game,new Options{Cursor="original"},null);
            status=engine.Status(game);
            Check(Same(initial,Snapshot(game))&&!File.Exists(record)&&status.Cursor==null&&!status.CursorInstalled,"original gives back the game's cursors and forgets the set");
            engine.Install(game,new Options{Cursor="original"},null);
            Check(Same(initial,Snapshot(game)),"original without a custom cursor changes nothing");

            // HUD first, cursor second. Zors ships its own normal and pan cursors, but no link cursor.
            var zorsHud=new Options{Hud=true,Layout="zors",ClickThrough=false,Customization=new HudCustomization{Resources="center"}};
            engine.Install(game,zorsHud,null);
            Check(now(0)==art("zors",0)&&now(1)==vanilla[1]&&now(2)==art("zors",2),"Zors installs its own cursors while no custom set exists");
            engine.Install(game,neon,null);
            Check(whole(neon)&&engine.Status(game).Cursor=="neon"&&engine.Status(game).Layout=="zors","a custom set overrides the installed HUD's cursors");
            engine.Install(game,new Options{Cursor="original"},null);
            Check(now(0)==art("zors",0)&&now(1)==vanilla[1]&&now(2)==art("zors",2)&&!engine.Status(game).CursorInstalled,"original brings back the cursors of the Zors HUD that stays installed");

            var dot=CursorSet("dot","l",40);
            engine.Install(game,neon,null);engine.Install(game,dot,null);
            status=engine.Status(game);
            Check(custom(dot,1)&&now(0)==art("zors",0)&&now(2)==art("zors",2)&&status.Cursor=="dot","a narrower set returns the other roles to the installed HUD");
            engine.Install(game,new Options{Hud=true,Layout="compact"},null);
            Check(custom(dot,1)&&now(0)==vanilla[0]&&now(2)==vanilla[2]&&engine.Status(game).Cursor=="dot","a HUD switch keeps the custom role and drops the old HUD's cursors");
            engine.Install(game,new Options{Cursor="original"},null);
            Check(allVanilla(),"original after a HUD switch does not bring back the previous HUD's cursors");
            engine.Install(game,neon,null);engine.Install(game,dot,null);
            Check(custom(dot,1)&&now(0)==vanilla[0]&&now(2)==vanilla[2],"a narrower set returns the other roles to the originals");

            // Cursor first, HUD second.
            engine.Install(game,neon,null);
            engine.Install(game,zorsHud,null);
            Check(whole(neon)&&engine.Status(game).Cursor=="neon"&&engine.Status(game).Layout=="zors","installing Zors keeps the custom cursor");
            foreach(string layout in new[]{"compact","grib","tactical","minimalist"}){
                engine.Install(game,new Options{Hud=true,Layout=layout},null);
                status=engine.Status(game);
                Check(whole(neon)&&status.Cursor=="neon"&&status.Layout==layout,"switching the HUD to "+layout+" keeps the custom cursor");
            }
            engine.Install(game,new Options{Crosshair="cross",SkipIntro=true},null);
            Check(whole(neon)&&engine.Status(game).Cursor=="neon","unrelated installs keep the custom cursor");
            engine.Install(game,new Options{Cursor="original"},null);
            Check(Enumerable.Range(0,3).All(i=>now(i)==art("minimalist",i)),"original under Minimalist brings back its three cursors");
            engine.Install(game,new Options{Hud=true,Layout="compact"},null);
            Check(allVanilla(),"leaving Minimalist then removes the cursors it was given back");

            // Both in one operation.
            var both=CursorSet("dot","l",40);both.Hud=true;both.Layout="zors";
            engine.Install(game,both,null);
            Check(custom(both,1)&&now(0)==art("zors",0)&&now(2)==art("zors",2),"one operation takes the missing roles from the new HUD");
            var over=CursorSet("neon","nlp",10);over.Hud=true;over.Layout="minimalist";
            engine.Install(game,over,null);
            Check(whole(over)&&engine.Status(game).Layout=="minimalist","a set installed with Minimalist overrides all its cursors");
            engine.Install(game,new Options{Hud=true,Layout="zors",Cursor="original"},null);
            Check(now(0)==art("zors",0)&&now(1)==vanilla[1]&&now(2)==art("zors",2)&&!File.Exists(record),"original with a HUD switch uses the new HUD's cursors");
            engine.Install(game,neon,null);
            engine.Install(game,new Options{Hud=true,Layout="compact",Cursor="original"},null);
            Check(allVanilla()&&!engine.Status(game).CursorInstalled,"original with a switch to a HUD without cursors restores the originals");
            Check(engine.Restore(game,null).Count==0&&Same(initial,Snapshot(game)),"full restore returns byte-identical originals after HUD and cursor mixes");

            engine.Install(game,neon,null);
            engine.Install(game,zorsHud,null);
            Check(engine.Restore(game,null).Count==0&&Same(initial,Snapshot(game))&&!engine.Status(game).CursorInstalled&&engine.Status(game).Cursor==null,"full restore removes a custom cursor installed under a HUD");
            engine.Install(game,zorsHud,null);engine.Install(game,neon,null);
            Check(engine.Restore(game,null).Count==0&&Same(initial,Snapshot(game)),"full restore returns originals when the HUD came first");

            // A cursor does not need a compatible HUD.
            File.WriteAllText(hudFile,"another mod");
            engine.Install(game,neon,null);
            Check(whole(neon)&&!engine.Status(game).HudCompatible&&File.ReadAllText(hudFile)=="another mod","a cursor installs over an incompatible HUD without touching it");
            engine.Restore(game,null);
            File.Copy(Path.Combine(root,@"original\hud.lua"),hudFile,true);
            Check(Same(initial,Snapshot(game)),"cursor-only restore returns originals");

            // A HUD replaced outside the installer is not a source of cursor art.
            engine.Install(game,zorsHud,null);engine.Install(game,neon,null);
            File.WriteAllText(hudFile,"steam update");
            engine.Install(game,new Options{Cursor="original"},null);
            Check(allVanilla()&&File.ReadAllText(hudFile)=="steam update","original ignores a HUD that was replaced outside the installer");
            engine.Restore(game,null);
            File.Copy(Path.Combine(root,@"original\hud.lua"),hudFile,true);
            Check(Same(initial,Snapshot(game)),"restore after an external HUD change keeps the originals intact");

            engine.Install(game,new Options{Hud=true,Layout="compact"},null);engine.Install(game,neon,null);
            File.Copy(engine.Payload(@"layouts\zors\hud.lua"),hudFile,true);
            engine.Install(game,new Options{Cursor="original"},null);
            Check(engine.Status(game).Layout=="zors"&&allVanilla(),"original takes art only from a HUD this installer put there");
            engine.Restore(game,null);
            File.Copy(Path.Combine(root,@"original\hud.lua"),hudFile,true);
            Check(Same(initial,Snapshot(game)),"restore after a hand-copied HUD keeps the originals intact");

            // Rollback.
            Directory.CreateDirectory(record);
            Reject(()=>engine.Install(game,neon,null),"a failing cursor record write is reported");
            Check(Same(initial,Snapshot(game))&&!File.Exists(stateFile),"a failure at the cursor record rolls back files and state");
            Directory.Delete(record);
            engine.Install(game,zorsHud,null);engine.Install(game,neon,null);
            var before=Snapshot(game);string beforeState=File.ReadAllText(stateFile),beforeRecord=File.ReadAllText(record);
            foreach(var attempt in new[]{CursorSet("dot","l",40),new Options{Cursor="original"}}){
                var options=attempt;
                foreach(int failAt in new[]{2,3,4}){
                    int stop=failAt;
                    Reject(()=>engine.Install(game,options,(step,total,text)=>{if(step==stop)throw new IOException("injected write failure");}),"injected failure at step "+stop+" while installing "+options.Cursor);
                    Check(Same(before,Snapshot(game))&&File.ReadAllText(stateFile)==beforeState&&File.ReadAllText(record)==beforeRecord,"step "+stop+" failure of "+options.Cursor+" rolls back files and metadata");
                }
            }
            string normalBackup=Path.Combine(backup,Engine.CursorFiles[1]);
            byte[] goodBackup=File.ReadAllBytes(normalBackup);File.WriteAllText(normalBackup,"corrupt");
            Reject(()=>engine.Install(game,new Options{Cursor="original"},null),"original rejects a corrupt cursor backup");
            Check(Same(before,Snapshot(game))&&File.ReadAllText(record)==beforeRecord,"a corrupt cursor backup causes no partial change");
            File.WriteAllBytes(normalBackup,goodBackup);

            // Damaged metadata must not block anything.
            foreach(string broken in new[]{"broken","null","{}","{\"id\":\"neon\",\"hashes\":{\"..\\\\x\":\"0\"}}","{\"id\":\"neon\",\"size\":\"big\",\"hashes\":7}"}){
                File.WriteAllText(record,broken);status=engine.Status(game);
                Check(status.Cursor==null&&status.CursorInstalled&&status.Layout=="zors","damaged cursor record is ignored: "+broken);
            }
            engine.Install(game,neon,null);
            Check(engine.Status(game).Cursor=="neon","reinstalling repairs a damaged cursor record");

            // Files changed by the player or Steam are never overwritten.
            string normal=Path.Combine(game,Engine.CursorFiles[0]);
            File.WriteAllText(normal,"changed by player");
            status=engine.Status(game);
            Check(status.Cursor==null&&status.CursorInstalled,"a changed file ends the set but the remaining cursor files are still reported");
            engine.Install(game,new Options{Hud=true,Layout="minimalist"},null);
            Check(File.ReadAllText(normal)=="changed by player"&&custom(neon,1)&&custom(neon,2),"a HUD install leaves a changed cursor file alone");
            before=Snapshot(game);
            Reject(()=>engine.Install(game,CursorSet("dot","nl",40),null),"a new set refuses to overwrite a changed cursor file");
            Check(Same(before,Snapshot(game)),"the refused set leaves every file as it was");
            engine.Install(game,new Options{Cursor="original"},null);
            Check(File.ReadAllText(normal)=="changed by player"&&now(1)==art("minimalist",1)&&now(2)==art("minimalist",2)&&!engine.Status(game).CursorInstalled,"original keeps the changed file and gives the others the HUD's art");
            Check(engine.Restore(game,null).Count==0&&File.ReadAllText(normal)=="changed by player","the released file is no longer managed by restore");
            File.WriteAllText(normal,"vanilla mouse_normal.dds");
            Check(Same(initial,Snapshot(game)),"everything else is back to the originals");
            engine.Install(game,neon,null);File.WriteAllText(normal,"changed by player");
            var skipped=engine.Restore(game,null);
            Check(skipped.Count==1&&skipped[0]==Engine.CursorFiles[0]&&File.ReadAllText(normal)=="changed by player"&&now(1)==vanilla[1],"full restore skips a changed cursor file and restores the rest");

            // Steam "verify files" puts the game's cursors back behind the installer's back.
            File.WriteAllText(normal,"vanilla mouse_normal.dds");
            Action verify=()=>{foreach(string name in Engine.CursorNames)File.WriteAllText(Path.Combine(game,@"data\ui\textures",name),"vanilla "+name);};
            engine.Install(game,neon,null);verify();
            status=engine.Status(game);
            Check(status.Cursor==null&&!status.CursorInstalled,"verified files are no longer reported as a custom cursor");
            var again=CursorSet("dot","nl",40);engine.Install(game,again,null);
            Check(custom(again,0)&&custom(again,1)&&now(2)==vanilla[2],"a new set installs after Steam verified the files");
            verify();engine.Install(game,zorsHud,null);
            Check(now(0)==art("zors",0)&&now(2)==art("zors",2),"a HUD brings its cursors after Steam verified the files");
            Check(engine.Restore(game,null).Count==0&&Same(initial,Snapshot(game)),"restore after a Steam verify returns byte-identical originals");
        } finally {if(game.StartsWith(Path.Combine(root,"build")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))Directory.Delete(game,true);}
    }
    public static int Main(string[] args) {
        string root=Path.GetFullPath(args[0]), game=Path.Combine(root,"build","native-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(game,"data","ui","screens"));
        try {
            File.WriteAllText(Path.Combine(game,"Forts.exe"),"test fixture");
            foreach (string file in new[]{"hud.lua","transaction.lua"}) File.Copy(Path.Combine(root,"original",file),Path.Combine(game,"data","ui","screens",file));
            File.Copy(Path.Combine(root,"original","uisprites.lua"),Path.Combine(game,"data","ui","uisprites.lua"));
            Directory.CreateDirectory(Path.Combine(game,"data","ui","textures"));
            foreach (string file in new[]{"mouse_target.dds","mouse_target_painted.dds"}) File.Copy(Path.Combine(root,"textures","vanilla",file),Path.Combine(game,"data","ui","textures",file));
            foreach (string file in Engine.CursorNames) File.WriteAllText(Path.Combine(game,"data","ui","textures",file),"vanilla "+file);
            string[] scalableTextures={"extinguisher","under_construction","under_construction_grey","repair","repair_grey","scrap","scrap_grey"};
            foreach(string name in scalableTextures)File.Copy(Path.Combine(root,@"setup\payload\icons\compact",name+".dds"),Path.Combine(game,@"data\ui\textures",name+".dds"));
            var engine=new Engine(Path.Combine(root,"setup"));
            var initial=Snapshot(game);
            Check(engine.Status(game).HudCompatible,"vanilla compatibility");
            const string sprites=@"data\ui\uisprites.lua";
            string spriteFile=Path.Combine(game,sprites);
            string stock=Engine.Hash(spriteFile);
            string legacy=engine.Payload(@"legacy\uisprites.lua");
            string modernTable=engine.Payload(@"hud\"+sprites);
            Check(stock=="5D9F636D552217C78450AD4324207673D62279DB92335C63604F44CC10716BF3","fixture uses Forts 1.40 r23208");
            Check(Engine.Hash(legacy)=="96AC1727931C6115738A9F6356631CBB93F5017B02B63F90DB6840A1AC3DFC67","1.39 sprite table matches Setup 1.20.4");
            string table=System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(modernTable));
            Check(new[]{"mouse_door","mouse_blocked","missile_targeting"}.All(table.Contains),"1.40 retains the new targeting sprites");
            var update=CursorSet("neon","nlp",20);
            update.Hud=true;update.Crosshair="cross";update.Size=80;update.SkipIntro=true;update.Icons["repair"]=40;
            File.Copy(legacy,spriteFile,true);
            engine.Install(game,update,null);
            Check(Engine.Hash(spriteFile)==Engine.Hash(legacy)&&engine.Status(game).HudInstalled,"legacy HUD uses 1.39 sprites");
            // Steam restores stock files but leaves our backup and custom art.
            File.Copy(Path.Combine(root,@"original\uisprites.lua"),spriteFile,true);
            foreach(string rel in new[]{@"data\ui\screens\hud.lua",@"data\ui\screens\transaction.lua",Engine.CrossFiles[0],Engine.CursorFiles[1],@"data\ui\textures\repair.dds"})
                File.Copy(Path.Combine(game,Engine.BackupName,rel),Path.Combine(game,rel),true);
            File.Delete(Path.Combine(game,@"data\db\constants_user.lua"));
            string bak=Path.Combine(game,Engine.BackupName,sprites);
            Reject(()=>engine.Install(game,update,(step,total,label)=>{if(step==total)throw new IOException("injected");}),"failed migration aborts the transaction");
            Check(Engine.Hash(spriteFile)==stock&&Engine.Hash(bak)==Engine.Hash(legacy),"failed migration rolls back both game and backup");
            engine.Install(game,update,null);
            var upgraded=engine.Status(game);
            Check(upgraded.HudInstalled&&upgraded.Crosshair=="cross"&&upgraded.Cursor=="neon"&&upgraded.SkipIntro&&upgraded.Icons["repair"]==40,"all components reinstall after a partial Steam reset");
            Check(Engine.Hash(spriteFile)==Engine.Hash(modernTable)&&Engine.Hash(bak)==stock,"1.40 gets its own sprite table and fresh backup");
            File.WriteAllText(spriteFile,"external modification");
            Reject(()=>engine.Install(game,update,null),"unknown sprite tables stay protected");
            Check(File.ReadAllText(spriteFile)=="external modification","foreign sprites survive refused reinstall");
            File.Copy(modernTable,spriteFile,true);
            Check(engine.Restore(game,null).Count==0&&Same(initial,Snapshot(game)),"migration restores the shipping 1.40 originals");
            Reject(() => Engine.SafePath(game,"..\\outside"),"reject path traversal");
            Reject(() => Engine.SafePath(game,game),"reject absolute path");
            Reject(() => engine.Install(game,new Options{Hud=true,Layout="unknown"},null),"reject unknown layout before writes");
            Check(Same(initial,Snapshot(game)),"invalid choice leaves game untouched");
            var resized=new Options();
            resized.IconSizes["upgrade"]=50;
            Reject(()=>engine.Install(game,resized,null),"size settings are limited to the supported icons");
            resized.IconSizes.Clear();
            resized.IconSizes["scrap"]=5;
            Reject(()=>engine.Install(game,resized,null),"reject icon scales below 10 percent");
            Check(Same(initial,Snapshot(game)),"invalid icon sizes leave original files intact");
            var hidden=new Options();hidden.Icons["under_construction"]=0;
            engine.Install(game,hidden,null);
            Check(engine.Status(game).Icons["under_construction"]==0&&new[]{"under_construction","under_construction_grey"}.All(id=>{
                byte[] dds=File.ReadAllBytes(Path.Combine(game,@"data\ui\textures",id+".dds"));
                return dds.Skip(HudCustomization.BgraPixelOffset(dds)+3).Where((b,i)=>i%4==0).All(b=>b==0);
            }),"zero opacity hides construction and its grey progress layer");
            hidden.Icons["under_construction"]=100;engine.Install(game,hidden,null);
            var faded=new Options();faded.Icons["scrap"]=35;faded.Icons["repair"]=60;
            engine.Install(game,faded,null);
            File.WriteAllText(Path.Combine(game,Engine.BackupName,"icons.json"),"{\"scrap\":35,\"repair\":60}");
            Check(engine.Status(game).IconSizes.Values.All(size=>size==100),"legacy installations load at original icon size");
            resized.IconSizes["extinguisher"]=10;resized.IconSizes["under_construction"]=65;resized.IconSizes["repair"]=40;resized.IconSizes["scrap"]=50;
            engine.Install(game,resized,null);
            var scaledStatus=engine.Status(game);
            Check(resized.IconSizes.All(p=>scaledStatus.IconSizes[p.Key]==p.Value)&&faded.Icons.All(p=>scaledStatus.Icons[p.Key]==p.Value),"size-only install persists each scale and keeps existing opacity");
            foreach(string name in scalableTextures){
                string id=name.Replace("_grey","");
                byte[] data=File.ReadAllBytes(Path.Combine(game,@"data\ui\textures",name+".dds"));
                byte[] originalTexture=File.ReadAllBytes(engine.Payload(@"icons\compact\"+name+".dds"));
                int stride=BitConverter.ToInt32(data,16)*4, height=BitConverter.ToInt32(data,12);
                int inset=(int)Math.Round(height*(100-resized.IconSizes[id])/200.0);
                var alpha=data.Skip(128).Where((b,i)=>i%4==3).ToArray();
                Check(data.Take(128).SequenceEqual(originalTexture.Take(128))&&alpha.Any(a=>a>0)
                    &&alpha.Take(inset*stride/4).Concat(alpha.Skip((height-inset)*stride/4)).All(a=>a==0)
                    &&alpha.Max()<=255*scaledStatus.Icons[id]/100,"scaled "+name+" keeps a transparent border, DDS dimensions and opacity");
            }
            string gameExtinguisher=Path.Combine(game,@"data\ui\textures\extinguisher.dds");
            string gameScrap=Path.Combine(game,@"data\ui\textures\scrap.dds");
            string scaledExtinguisher=Engine.Hash(gameExtinguisher);
            string scaledScrap=Engine.Hash(gameScrap);
            engine.Install(game,resized,null);
            Check(Engine.Hash(gameScrap)==scaledScrap,"reapplying size uses original art and never rescales an installed variant");
            faded.Icons["scrap"]=100;faded.Icons["repair"]=100;engine.Install(game,faded,null);
            Check(Engine.Hash(gameExtinguisher)==scaledExtinguisher&&engine.Status(game).IconSizes["scrap"]==50&&engine.Status(game).Icons["scrap"]==100&&Engine.Hash(gameScrap)!=scaledScrap,"opacity-only changes keep all selected sizes");
            foreach(string id in resized.IconSizes.Keys.ToArray())resized.IconSizes[id]=10;
            engine.Install(game,resized,null);
            Check(scalableTextures.All(name=>File.ReadAllBytes(Path.Combine(game,@"data\ui\textures",name+".dds")).Skip(131).Where((b,i)=>i%4==0).Any(a=>a>0)),"all seven icon textures retain visible pixels at 10 percent");
            foreach(string id in resized.IconSizes.Keys.ToArray())resized.IconSizes[id]=100;
            engine.Install(game,resized,null);
            Check(Same(initial,Snapshot(game)),"resetting to 100 percent restores original icon bytes");
            Check(Engine.CanCustomize("zors"),"Zors supports resource placement customization");
            Check(Engine.IconIds.Contains("scrap"),"demolition has its own opacity setting");
            string mouseGame=Path.Combine(root,"build","native-mouse-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(mouseGame);
            foreach(string file in Directory.GetFiles(game,"*",SearchOption.AllDirectories)){string dst=Path.Combine(mouseGame,file.Substring(game.Length+1));Directory.CreateDirectory(Path.GetDirectoryName(dst));File.Copy(file,dst);}
            try {foreach(string layout in new[]{"compact","zors","minimalist","tactical","grib"})foreach(bool through in new[]{false,true}){
                var setting=new Options{Hud=true,Layout=layout,ClickThrough=through,Customization=Engine.CanCustomize(layout)?new HudCustomization():null};
                engine.Install(mouseGame,setting,null);var current=engine.Status(mouseGame);
                Check(current.Layout==layout&&current.ClickThrough==through,"transparent HUD mouse choice persists for "+layout+" "+through);
                string rel=setting.Customization==null?@"layouts\"+layout+@"\hud.lua":@"customization\variants\"+layout+"\\"+setting.Customization.For(layout).Key+".lua";
                string source=engine.Payload((through?"":@"mouse-blocking\")+rel);
                Check(Engine.Hash(Path.Combine(mouseGame,@"data\ui\screens\hud.lua"))==Engine.Hash(source),"selected mouse behavior is installed for "+layout+" "+through);
            }
            Check(engine.Restore(mouseGame,null).Count==0&&Same(initial,Snapshot(mouseGame)),"restoring after both HUD mouse modes returns originals");
            } finally {if(mouseGame.StartsWith(Path.Combine(root,"build")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))Directory.Delete(mouseGame,true);}
            Check(Engine.PreservesCrosshairColours("duo_cross")&&Engine.PreservesCrosshairColours("neo_prism"),"Duo and Neo preserve their contrasting accent colours");
            Check(!Engine.PreservesCrosshairColours(null)&&!Engine.PreservesCrosshairColours("cross"),"ordinary crosshairs still support tinting");
            foreach(string id in new[]{"duo_cross","neo_prism"})foreach(int size in new[]{50,100,150,200}){
                engine.Install(game,new Options{Crosshair=id,Color="green",Size=size},null);
                var accent=engine.Status(game);
                string source=engine.Payload(@"crosshairs\"+id+(size<100?@"\sizes\"+size:""));
                Check(accent.Crosshair==id&&accent.Size==size&&accent.Color=="white"&&Engine.CrossFiles.All(file=>Engine.Hash(Path.Combine(game,file))==Engine.Hash(Path.Combine(source,Path.GetFileName(file)))),id+" preserves both DDS colours and size at "+size+"%");
            }
            Check(engine.Restore(game,null).Count==0&&Same(initial,Snapshot(game)),"Duo / Neo restore the original cursor and remove size configuration");
            Check(Engine.LayoutIds.Contains("grib")&&Engine.CanCustomize("grib"),"Grib is an installable HUD with resource placement settings");
            var options=new Options { Hud=true,Layout="zors",Crosshair="zors",Size=150,SkipIntro=true };
            options.Icons["repair"]=50;
            engine.Install(game,options,null);
            var installed=engine.Status(game);
            Check(installed.Layout=="zors" && installed.HasBackup,"Zors install and status");
            Check(installed.Crosshair=="zors" && installed.Size==150,"crosshair size config");
            Check(installed.SkipIntro && installed.Icons["repair"]==50,"intro and icon opacity");
            var beforeFailure=Snapshot(game);
            string stateFile=Path.Combine(game,Engine.BackupName,"state.json");
            string beforeState=File.ReadAllText(stateFile);
            Reject(() => engine.Install(game,new Options{Hud=true,Layout="compact"},(step,total,text)=>{if(step==3)throw new IOException("injected write failure");}),"injected mid-install failure");
            Check(Same(beforeFailure,Snapshot(game))&&File.ReadAllText(stateFile)==beforeState,"failed install rolls back files and preserves metadata");
            engine.Install(game,new Options{Hud=true,Layout="compact",Crosshair="scope",Color="cyan",Size=75,SkipIntro=false},null);
            installed=engine.Status(game);
            Check(installed.Layout=="compact" && installed.Color=="cyan" && installed.Size==75,"switch layout and tinted crosshair");
            Check(!installed.SkipIntro,"disable intro override");
            var custom=new HudCustomization{Resources="corner",Cards=65,Background=0,Hue=90,Indicators=true};
            engine.Install(game,new Options{Hud=true,Layout="tactical",Customization=custom},null);
            installed=engine.Status(game);
            Check(installed.Layout=="tactical"&&installed.Customization.Resources=="corner"&&installed.Customization.Hue==90,"custom profile and Tactical layout persist");
            Check(Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"))==Engine.Hash(engine.Payload(@"customization\variants\tactical\corner-65-0-1.lua")),"actual installed Lua matches chosen custom layout");
            string cornerHash=Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"));
            custom.Resources="center";custom.Cards=100;custom.Background=50;custom.Indicators=false;
            engine.Install(game,new Options{Hud=true,Layout="tactical",Customization=custom},null);
            Check(Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"))!=cornerHash&&engine.Status(game).Customization.Resources=="center","resource placement is selectable, not hardcoded");
            custom.White=true;engine.Install(game,new Options{Hud=true,Layout="tactical",Customization=custom},null);
            byte[] play=File.ReadAllBytes(Path.Combine(game,@"data\ui\textures\HUD\custom\Play-A.dds"));int playStart=HudCustomization.BgraPixelOffset(play);
            Check(engine.Status(game).Customization.White&&Enumerable.Range(0,(play.Length-playStart)/4).All(i=>{int o=playStart+i*4,mx=Math.Max(play[o],Math.Max(play[o+1],play[o+2])),mn=Math.Min(play[o],Math.Min(play[o+1],play[o+2]));return play[o+3]==0||mx-mn<=7;}),"white HUD installs neutral button textures and persists");
            Check(Engine.Hash(Path.Combine(game,@"data\ui\textures\HUD\custom\Play-A.dds"))==Engine.Hash(engine.Payload(@"customization\white\HUD\custom\Play-A.dds")),"white HUD icon buttons use the generated art byte for byte");
            Check(Engine.Hash(Path.Combine(game,@"data\ui\textures\HUD\custom\tactical_panel.dds"))!=Engine.Hash(engine.Payload(@"layouts\tactical\textures\HUD\custom\tactical_panel.dds")),"white HUD still recolours panels");
            custom.White=false;
            foreach(bool white in new[]{true,false}){
                custom.White=white;custom.Hue=white?0:90;engine.Install(game,new Options{Hud=true,Layout="tactical",Skin="base",Customization=custom},null);
                string chrome=Path.Combine(game,@"data\ui\textures\HUD\skin_base");
                Check(!File.Exists(Path.Combine(chrome,"pausebg.dds"))&&!File.Exists(Path.Combine(chrome,"UI-Victory.dds"))&&!Directory.Exists(Path.Combine(chrome,"replay"))&&Engine.KeepsOriginalColours(@"data\ui\textures\HUD\skin_base\pausebg.dds"),(white?"white":"hue")+" HUD leaves the pause menu, end screens and replay UI untouched");
            }
            custom.White=false;custom.Hue=90;
            byte[] sample=File.ReadAllBytes(engine.Payload(@"layouts\tactical\textures\HUD\custom\Pause-A.dds"));
            var shifted=HudCustomization.ShiftHue(sample,90);
            Check(!sample.SequenceEqual(shifted)&&Enumerable.Range(0,(sample.Length-128)/4).All(i=>sample[131+i*4]==shifted[131+i*4]),"hue changes texture pixels and preserves alpha");
            Reject(()=>engine.Install(game,new Options{Hud=true,Customization=new HudCustomization{Resources="../bad"}},null),"reject invalid customization values");
            var mini=new Options{Hud=true,Layout="minimalist",Customization=new HudCustomization{Hue=-15,Resources="corner",Cards=80,Background=0}};
            mini.Icons["extinguisher"]=50;mini.Icons["under_construction"]=70;mini.Icons["repair"]=70;
            engine.Install(game,mini,null);
            Check(engine.Status(game).Layout=="minimalist"&&engine.Status(game).Icons["extinguisher"]==50,"Minimalist installs with separately selected icon opacity");
            Check(engine.Status(game).Customization==null&&Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"))==Engine.Hash(engine.Payload(@"layouts\minimalist\hud.lua")),"Minimalist ignores inherited HUD customization and uses original layout");
            Check(Engine.Hash(Path.Combine(game,@"data\ui\textures\HUD\skin_base\PanelSpy.dds"))==Engine.Hash(engine.Payload(@"layouts\minimalist\textures\HUD\skin_base\PanelSpy.dds")),"Minimalist texture is byte-identical and not tinted");
            Check(!File.Exists(Path.Combine(game,@"data\ui\textures\HUD\custom\customization_panel.dds")),"switching away removes custom backdrops");
            engine.Install(game,new Options{Hud=true,Layout="zors",Customization=custom},null);
            var zors=engine.Status(game).Customization;
            Check(zors!=null&&zors.Resources=="center"&&zors.Cards==80&&zors.Background==0&&zors.Hue==0&&!zors.White&&zors.Indicators,"Zors keeps the resource position and discards Tactical-only settings");
            Check(Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"))==Engine.Hash(engine.Payload(@"customization\variants\zors\center-80-0-1.lua")),"Zors installs the selected centre resource layout");
            custom.Resources="corner";custom.White=true;
            engine.Install(game,new Options{Hud=true,Layout="zors",Customization=custom},null);
            Check(engine.Status(game).Customization.Resources=="corner"&&Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"))==Engine.Hash(engine.Payload(@"customization\variants\zors\corner-80-0-1.lua")),"Zors installs and persists the bottom-right resource layout");
            Check(Engine.Hash(Path.Combine(game,@"data\ui\textures\HUD\custom\zors_corner.dds"))==Engine.Hash(engine.Payload(@"layouts\zors\textures\HUD\custom\zors_corner.dds"))&&Engine.Hash(Path.Combine(game,@"data\ui\textures\HUD\skin_base\PanelSpy.dds"))==Engine.Hash(engine.Payload(@"layouts\zors\textures\HUD\skin_base\PanelSpy.dds")),"Zors corner art and existing purple textures stay byte-identical");
            engine.Install(game,new Options{Hud=true,Layout="compact"},null);
            Check(!File.Exists(Path.Combine(game,@"data\ui\textures\HUD\custom\zors_corner.dds")),"switching away from Zors removes its resource art");
            foreach(bool click in new[]{true,false}){
                var plain=new HudCustomization{Resources="center",Tabs=false};
                engine.Install(game,new Options{Hud=true,Layout="compact",ClickThrough=click,Customization=plain},null);
                string expected=(click?"":@"mouse-blocking\")+@"customization\variants\compact\center-80-0-1-notabs.lua";
                Check(Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"))==Engine.Hash(engine.Payload(expected))&&!engine.Status(game).Customization.Tabs,"Starkoff without category tabs installs its own layout"+(click?"":" (mouse-blocking)")+" and remembers it");
            }
            Check(new HudCustomization{Tabs=false}.For("zors").Tabs&&!new HudCustomization{Tabs=false}.For("compact").Tabs,"only Starkoff can hide the category tabs");
            engine.Install(game,new Options{Hud=true,Layout="compact"},null);
            foreach(string placement in new[]{"corner","center"}){
                engine.Install(game,new Options{Hud=true,Layout="grib",Crosshair="grib",Color="cyan",Size=150,Customization=new HudCustomization{Resources=placement,Hue=90,White=true}},null);
                var mushroom=engine.Status(game);
                Check(mushroom.Layout=="grib"&&mushroom.Customization.Resources==placement&&mushroom.Customization.Hue==0&&!mushroom.Customization.White,"Grib "+placement+" installs and persists without Tactical styling");
                Check(Engine.Hash(Path.Combine(game,@"data\ui\screens\hud.lua"))==Engine.Hash(engine.Payload(@"customization\variants\grib\"+placement+"-80-0-1.lua")),"Grib "+placement+" installs the selected Lua bytes");
                Check(mushroom.Crosshair=="grib"&&mushroom.Size==150&&mushroom.Color=="white"&&Engine.Hash(Path.Combine(game,@"data\ui\textures\mouse_target.dds"))==Engine.Hash(engine.Payload(@"crosshairs\grib\mouse_target.dds")),"Grib keeps the mushroom colours and cursor size");
            }
            engine.Install(game,new Options{Hud=true,Layout="compact",Crosshair="cross"},null);
            Check(!File.Exists(Path.Combine(game,@"data\ui\textures\HUD\custom\grib_corner.dds")),"leaving Grib removes the mushroom backing");
            string cursorBefore=Engine.Hash(Path.Combine(game,@"data\ui\textures\mouse_target.dds"));
            var demolition=new Options{Hud=true,Layout="grib"};demolition.Icons["scrap"]=25;
            engine.Install(game,demolition,null);
            byte[] scrap=File.ReadAllBytes(Path.Combine(game,@"data\ui\textures\scrap.dds")),opaqueScrap=File.ReadAllBytes(engine.Payload(@"icons\grib\scrap.dds"));
            int scrapOffset=HudCustomization.BgraPixelOffset(scrap);
            Check(engine.Status(game).Icons["scrap"]==25&&Enumerable.Range(0,(scrap.Length-scrapOffset)/4).All(i=>Math.Abs(scrap[scrapOffset+i*4+3]-opaqueScrap[scrapOffset+i*4+3]*0.25)<=1),"demolition opacity changes actual DDS alpha and persists");
            // The game draws scrap_grey under scrap: an opaque grey twin would turn a faded icon grey.
            byte[] scrapGrey=File.ReadAllBytes(Path.Combine(game,@"data\ui\textures\scrap_grey.dds")),opaqueGrey=File.ReadAllBytes(engine.Payload(@"icons\grib\scrap_grey.dds"));
            int greyOffset=HudCustomization.BgraPixelOffset(scrapGrey);
            Check(Enumerable.Range(0,(scrapGrey.Length-greyOffset)/4).All(i=>Math.Abs(scrapGrey[greyOffset+i*4+3]-opaqueGrey[greyOffset+i*4+3]*0.25)<=1),"demolition opacity also fades the grey progress twin");
            Check(Engine.Hash(Path.Combine(game,@"data\ui\textures\mouse_target.dds"))==cursorBefore,"Grib HUD alone keeps the independently selected cursor");
            demolition.Icons["scrap"]=100;engine.Install(game,demolition,null);
            Check(engine.Status(game).Icons["scrap"]==100&&Engine.Hash(Path.Combine(game,@"data\ui\textures\scrap.dds"))==Engine.Hash(engine.Payload(@"layouts\grib\textures\scrap.dds")),"demolition opacity can restore the original mushroom artwork");
            engine.Install(game,new Options{IconSizes=new Dictionary<string,int>{{"scrap",10}}},null);
            string smallGrib=Engine.Hash(gameScrap);
            engine.Install(game,new Options{Hud=true,Layout="compact"},null);
            Check(engine.Status(game).IconSizes["scrap"]==10&&Engine.Hash(gameScrap)!=smallGrib,"changing the HUD reuses the size with the new theme's artwork");
            byte[] dx10=File.ReadAllBytes(engine.Payload(@"layouts\minimalist\textures\HUD\skin_base\PanelSpy.dds"));
            byte[] rotated=HudCustomization.ShiftHue(dx10,30);
            Check(dx10.Take(148).SequenceEqual(rotated.Take(148))&&Enumerable.Range(0,(dx10.Length-148)/4).All(i=>dx10[151+i*4]==rotated[151+i*4]),"DX10 hue preserves its full header and alpha");
            var skipped=engine.Restore(game,null);
            Check(skipped.Count==0 && Same(initial,Snapshot(game)),"restore byte-identical originals after switching layouts");
            engine.Install(game,new Options{Hud=true,Layout="zors"},null);
            string hud=Path.Combine(game,"data","ui","screens","hud.lua"); File.WriteAllText(hud,"steam update");
            skipped=engine.Restore(game,null);
            Check(skipped.Contains("data\\ui\\screens\\hud.lua") && File.ReadAllText(hud)=="steam update","restore preserves Steam/external updates");
            File.Copy(Path.Combine(root,"original","hud.lua"),hud,true);
            engine.Install(game,new Options{Crosshair="cross",Size=100},null);
            string original=Path.Combine(game,Engine.BackupName,"data","ui","textures","mouse_target.dds");
            File.WriteAllText(original,"corrupt");
            var beforeBadRestore=Snapshot(game);
            Reject(() => engine.Restore(game,null),"reject corrupt backup");
            Check(Same(beforeBadRestore,Snapshot(game)),"corrupt backup causes no partial restoration");
            TimerChecks(root);
            CursorChecks(root);
            Console.WriteLine(checks+" ENGINE CHECKS PASSED"); return 0;
        } catch(Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { if (game.StartsWith(Path.Combine(root,"build")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) Directory.Delete(game,true); }
    }
}
