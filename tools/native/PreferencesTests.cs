using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using FortsSetup;
static class PreferencesTests {
 static int checks;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;Console.WriteLine("PASS "+name);}
 static void Pump(){var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);}
 static void Ready(WindowController c){while(c.Ready==null||!c.Ready.IsCompleted)Pump();Pump();}
 // Cursor choices at store level; no window is involved.
 static void CursorStore(string dir){
  Directory.CreateDirectory(dir);
  var store=new Preferences(dir);string settings=Path.Combine(dir,"settings.json");
  Func<byte,byte[]> png=fill=>new byte[]{0x89,0x50,0x4E,0x47,0x0D,0x0A,0x1A,0x0A,fill,fill};
  byte[] huge=new byte[Preferences.MaxCursorPng+1];Array.Copy(png(4),huge,8);
  var sources=new Dictionary<string,CursorSource>{
   {"mouse_normal.dds",new CursorSource{Png=png(1),HotX=3.5,HotY=4}},
   {"mouse_link.dds",new CursorSource{Png=png(2),HotX=16,HotY=Double.NaN}},
   {"mouse_pan.dds",new CursorSource{Png=huge}},
   {@"..\mouse_normal.dds",new CursorSource{Png=png(3)}}};
  Func<string,SavedPreferences> choice=id=>new SavedPreferences{Selection=new Options{Cursor=id,CursorColor="pink",CursorSize=70,CursorSources=sources,CursorTextures=new Dictionary<string,byte[]>{{"mouse_normal.dds",new byte[16512]}}}};
  Check(store.Save(choice("neon")),"a cursor choice saves");
  var o=store.Load().Selection;
  Check(o.Cursor=="neon"&&o.CursorColor=="pink"&&o.CursorSize==70&&o.CursorTextures==null,"cursor set, colour and size survive; textures are not stored");
  Check(o.CursorSources.Count==2&&o.CursorSources["mouse_normal.dds"].Png.SequenceEqual(png(1))&&o.CursorSources["mouse_normal.dds"].HotX==3.5&&o.CursorSources["mouse_normal.dds"].HotY==4&&o.CursorSources["mouse_link.dds"].HotX==16&&o.CursorSources["mouse_link.dds"].HotY==0,"custom cursor art and hotspots survive; oversized and unknown roles are dropped");
  var images=Directory.GetFiles(dir,"*.png");
  Check(images.Length==2&&images.All(file=>Path.GetFileNameWithoutExtension(file)==Engine.Hash(file))&&new FileInfo(settings).Length<4000,"cursor art uses sidecars named by SHA-256");
  string normal=images.Single(file=>File.ReadAllBytes(file).SequenceEqual(png(1)));
  File.WriteAllBytes(normal,png(9));o=store.Load().Selection;
  Check(o.Cursor=="neon"&&o.CursorSources.Count==1&&o.CursorSources.ContainsKey("mouse_link.dds"),"a damaged cursor image drops only its role");
  Check(store.Save(choice("neon"))&&store.Load().Selection.CursorSources.Count==2,"saving again repairs the damaged image");
  foreach(string file in Directory.GetFiles(dir,"*.png"))File.Delete(file);o=store.Load().Selection;
  Check(o.Cursor=="neon"&&o.CursorSources==null,"missing cursor images keep the other preferences usable");
  Check(store.Save(new SavedPreferences{Selection=new Options{CursorChoice="custom",CursorColor="green",CursorColorChosen=true}}),"an own tile without files saves");
  o=store.Load().Selection;
  Check(o.CursorChoice=="custom"&&o.CursorColorChosen&&o.CursorColor=="green"&&o.Cursor==null,"the chosen tile and a colour the player picked survive without files");
  Check(store.Save(choice("original"))&&store.Load().Selection.Cursor==null&&!File.ReadAllText(settings).Contains("original"),"restoring the original cursor is never kept as a pending action");
  File.WriteAllText(settings,"{\"Schema\":1,\"Selection\":{\"Cursor\":\"original\"}}");
  Check(store.Load().Selection.Cursor==null,"a stored restore action is ignored");
  File.WriteAllText(settings,"{\"Schema\":1,\"Selection\":{\"Layout\":\"zors\"}}");
  o=store.Load().Selection;
  Check(o.Layout=="zors"&&o.Cursor==null&&o.CursorColor=="black"&&o.CursorSize==100&&o.CursorSources==null,"settings written before cursors still load");
  File.WriteAllText(settings,"{\"Schema\":1,\"CursorImages\":{\"mouse_normal.dds\":{\"Image\":\"..\\\\x\"},\"mouse_link.dds\":null},\"Selection\":{\"Cursor\":\"../x\",\"CursorColor\":\"mauve\",\"CursorSize\":37}}");
  o=store.Load().Selection;
  Check(o.Cursor==null&&o.CursorColor=="black"&&o.CursorSize==35&&o.CursorSources==null,"invalid cursor values and references fall back safely");
 }
 [STAThread] static int Main(string[] args){
  string root=Path.GetFullPath(args[0]),dir=Path.Combine(root,"build","preferences-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  try{
   var store=new Preferences(dir);Check(store.Load()==null,"first launch has no saved profile");
   string pack=Path.Combine(root,"setup"),game=Path.Combine(dir,"game");
   Directory.CreateDirectory(Path.Combine(game,@"data\ui\screens"));File.WriteAllText(Path.Combine(game,"Forts.exe"),"fixture");
   foreach(string name in new[]{"hud.lua","transaction.lua"})File.Copy(Path.Combine(root,"original",name),Path.Combine(game,@"data\ui\screens",name));
   File.Copy(Path.Combine(root,@"original\uisprites.lua"),Path.Combine(game,@"data\ui\uisprites.lua"));
   var c=new WindowController(pack,game,"ru",true,null,store);c.Window.Show();Ready(c);
   c.SelectLayout("tactical");c.UI<CheckBox>("HudSwitch").IsChecked=true;c.UI<Slider>("SizeSlider").Value=145;
   c.UI<CheckBox>("CrossSwitch").IsChecked=false;c.UI<CheckBox>("ClickThroughSwitch").IsChecked=false;
   c.UI<CheckBox>("IntroSwitch").IsChecked=true;c.UI<RadioButton>("NavBackground").IsChecked=true;c.SelectBackgroundPreset("zors");
   c.ApplyBackgroundCrop(false,new Int32Rect(100,100,800,450));c.SelectCursor("classic");c.UI<Slider>("CursorSizeSlider").Value=70;var before=c.Selection();c.Window.Close();
   var saved=store.Load();Check(saved!=null&&saved.Selection.Layout=="tactical"&&saved.Selection.Size==145,"closing saves unapplied choices");
   Check(saved.Selection.IconSizes.Values.All(v=>v==100),"unmodified icon sizes are saved at their default");
   Check(saved.Selection.MenuBackground.SequenceEqual(before.MenuBackground)&&saved.Selection.MenuBackgroundSource.SequenceEqual(before.MenuBackgroundSource),"background and reversible crop survive reopening");
   Check(Directory.GetFiles(dir,"*.dds").Length==2,"background sources use binary sidecars");
   Check(new FileInfo(Path.Combine(dir,"settings.json")).Length<10000,"settings metadata stays small");
   var reopened=new WindowController(pack,game,saved.Language,true,saved.Selection,store);reopened.Window.Show();Ready(reopened);
   Check(reopened.Layout=="tactical"&&reopened.Selection().Size==145&&!reopened.Selection().ClickThrough&&reopened.Selection().Crosshair==null,"new window restores toggles and size");
   Check(reopened.Page=="HudPage"&&reopened.Selection().MenuBackground.SequenceEqual(before.MenuBackground),"new window opens on the first section and restores the background");
   Check(reopened.CursorChoice=="classic"&&reopened.Selection().CursorSize==70&&reopened.Selection().CursorTextures["mouse_normal.dds"].SequenceEqual(before.CursorTextures["mouse_normal.dds"]),"new window restores the cursor set and size");
   reopened.CompleteSelfUpdate("fixture.exe",file=>{Check(store.Load().Selection.Size==145,"choices are saved before updater starts");});
   string importedDds=Path.Combine(root,@"third_party\minimalist\textures\mouse_pan.dds");
   var original=CursorArt.ToDds(CursorArt.FromDds(File.ReadAllBytes(importedDds)));
   var importedStore=new Preferences(Path.Combine(dir,"imported-cursor"));
   var importWindow=new WindowController(pack,game,"en",true,null,importedStore);
   importWindow.Window.Show();Ready(importWindow);
   Check(importWindow.SetCursorFile(CursorRole.Pan,importedDds)&&importWindow.Selection().CursorTextures["mouse_pan.dds"].SequenceEqual(original),
       "importing a native DDS through the controller keeps its pixels");
   importWindow.UI<Slider>("CursorSizeSlider").Value=10;
   byte[] tiny=importWindow.Selection().CursorTextures["mouse_pan.dds"];
   Check(importWindow.Selection().CursorSize==10&&!tiny.SequenceEqual(original),"the cursor slider makes an imported DDS smaller at 10 percent");
   importWindow.Window.Close();
   var cursorWindow=new WindowController(pack,game,"en",true,importedStore.Load().Selection,importedStore);
   cursorWindow.Window.Show();Ready(cursorWindow);
   var cursor=cursorWindow.Selection();
   Check(cursor.CursorSize==10&&cursor.CursorSources["mouse_pan.dds"].CenteredPan&&cursor.CursorTextures["mouse_pan.dds"].SequenceEqual(tiny),
       "the 10 percent size and rendered DDS survive reopening");
   new Engine(pack).Install(game,new Options{Cursor=cursor.Cursor,CursorSize=cursor.CursorSize,CursorColor=cursor.CursorColor,CursorTextures=cursor.CursorTextures},null);
   Check(File.ReadAllBytes(Path.Combine(game,Engine.CursorFiles[2])).SequenceEqual(tiny),"the installer writes the 10 percent DDS from the preview to the game's cursor file");
   cursorWindow.Window.Close();
   saved=store.Load();saved.Language="en";saved.Selection.Skin="dlc2";saved.Selection.Color="cyan";saved.Selection.ColorChoice="cyan";saved.Selection.CrosshairChoice="neo_star";
   saved.Selection.Timers["reload_timer"]=0;saved.Selection.Timers["build_timer"]=135;saved.Selection.Icons["under_construction"]=0;
   saved.Selection.Icons["scrap"]=35;saved.Selection.IconSizes["scrap"]=10;saved.Selection.IconSizes["repair"]=40;
   saved.Selection.Customization=new HudCustomization{Resources="center",Cards=65,Background=50,Hue=45,White=true,Indicators=false};saved.Selection.RestoreBackground=true;
   Check(store.Save(saved),"updated version can save the same stable profile");
   var same=new Preferences(dir).Load();Check(same.Language=="en"&&same.Selection.Skin=="dlc2"&&same.Selection.Icons["scrap"]==35&&same.Selection.Customization.White,"language skin icons and customization survive a new store instance");
   var third=new WindowController(pack,game,same.Language,true,same.Selection,store);third.Window.Show();Ready(third);
   Check(third.Selection().Skin=="dlc2"&&third.Selection().ColorChoice=="cyan"&&third.Selection().CrosshairChoice=="neo_star"&&third.Selection().Icons["scrap"]==35,"saved skin colour disabled cursor and icon values win over installed state");
   Check(third.Selection().Timers["reload_timer"]==0&&third.Selection().Timers["build_timer"]==135&&third.Selection().Icons["under_construction"]==0,"hidden icons and scaled timers survive reopening");
   Check(third.Selection().IconSizes["scrap"]==10&&third.Selection().IconSizes["repair"]==40&&third.Selection().IconSizes["extinguisher"]==100,"saved sizes survive reopening the installer independently");
   Check(third.Selection().Customization.White&&third.Selection().Customization.Cards==65&&third.Selection().Customization.Resources=="center","custom HUD settings restore in the real controller");third.Window.Close();
   var languageWindow=new WindowController(pack,game,"ru",true,same.Selection,store);languageWindow.Window.Show();Ready(languageWindow);
   languageWindow.UI<RadioButton>("LangEn").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
   Check(store.Load().Language=="en","language switch saves the new language before replacing the old window");Pump();Pump();Application.Current.MainWindow.Close();
   Check(store.Load().Language=="en","closing the replacement window retains its new language");
   Check(store.Load().Selection.IconSizes["scrap"]==10,"icon size survives switching languages");
   Check(!same.Selection.RestoreBackground&&same.Selection.CrosshairChoice=="neo_star","inactive crosshair choice is retained and restore action is not rearmed");
   same.Selection.MenuCrop=new[]{0,0,-5,10};store.Save(same);Check(store.Load().Selection.MenuCrop==null,"invalid crop falls back to full image");
   foreach(string image in Directory.GetFiles(dir,"*.dds"))File.Delete(image);Check(store.Load().Selection.MenuBackground==null&&store.Load().Selection.Layout=="tactical","missing image keeps other preferences usable");
   File.WriteAllText(Path.Combine(dir,"settings.json"),"broken");Check(store.Load()==null,"corrupt metadata falls back safely");
   Check(!new Preferences(Path.Combine(dir,"settings.json")).Save(saved),"write failure is nonfatal");
   CursorStore(Path.Combine(dir,"cursor-store"));
   Console.WriteLine(checks+" PREFERENCES CHECKS PASSED");return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}
  finally{app.Shutdown();Directory.Delete(dir,true);}
 }
}
