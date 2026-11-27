using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace FortsSetup {
    // The "Cursor" page: stock sets, the cursors Windows is using now, or the player's own pictures,
    // for the three pointers the game draws (arrow, link hand, camera hand).
    public sealed partial class WindowController {
        const string KeepCursor="keep";
        string cursorChoice=KeepCursor,cursorColor="black";
        string userCursorColor;
        bool cursorSelectionRestored,cursorInGame;
        readonly Dictionary<object,CursorImage> cursorImages=new Dictionary<object,CursorImage>();
        CursorRole cursorRole=CursorRole.Pointer;
        readonly Dictionary<string,CursorSource> cursorSources=new Dictionary<string,CursorSource>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,string> cursorFileNames=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,RadioButton> cursorTiles=new Dictionary<string,RadioButton>(),cursorSwatches=new Dictionary<string,RadioButton>(),cursorRoles=new Dictionary<string,RadioButton>();
        Dictionary<CursorRole,string> windowsCursors=new Dictionary<CursorRole,string>();
        string cursorCacheKey;
        Dictionary<string,byte[]> cursorCache;
        BitmapSource cursorShown;
        Point cursorShownSpot;
        static readonly string[] RoleTitles={"Указатель","Ссылка","Камера"};
        static readonly string[] RoleNotes={"Меню, стройка, ремонт и перезарядка","Рука на ссылках в меню","Рука, когда двигаешь камеру"};
        static readonly Dictionary<string,string> cursorColorNames=new Dictionary<string,string>{{"black","Чёрный"},{"white","Белый"},{"blue","Синий"},{"purple","Фиолетовый"},{"pink","Розовый"},{"red","Красный"},{"orange","Оранжевый"},{"yellow","Жёлтый"},{"green","Зелёный"},{"cyan","Бирюзовый"}};

        static string FileOf(CursorRole role){return CursorArt.FileName(role);}
        static CursorSetInfo SetInfo(string id){return CursorArt.Sets.FirstOrDefault(s=>s.Id==id);}
        int CursorPercent {get{return (int)UI<Slider>("CursorSizeSlider").Value;}}
        public string CursorChoice {get{return cursorChoice;}}

        string CursorTitle(string id) {
            if(id==KeepCursor)return L("Не менять");
            if(id=="windows")return L("Из Windows");
            if(id=="custom")return L("Свой");
            var info=SetInfo(id);return info==null?id:L(info.Title);
        }

        void InitCursor(Options selection) {
            try{windowsCursors=CursorArt.WindowsSchemeFiles();}catch(Exception e){System.Diagnostics.Trace.WriteLine("Windows cursors: "+e.Message);}
            if(selection!=null&&selection.CursorSources!=null)foreach(var p in selection.CursorSources)cursorSources[p.Key]=p.Value;
            var roles=UI<StackPanel>("CursorRolePicker");
            for(int i=0;i<CursorArt.Roles.Length;i++){
                var role=CursorArt.Roles[i];
                cursorRoles[FileOf(role)]=Choice(roles,"RoleSeg",L(RoleTitles[i]),"CursorRole",FileOf(role),()=>{cursorRole=role;UpdateCursorPreview();});
            }
            AddCursorTile(KeepCursor,Cropped(CursorArt.RenderGameDefault(CursorRole.Pointer)));
            foreach(var info in CursorArt.Sets)AddCursorTile(info.Id,Cropped(CursorArt.RenderPreview(info.Id,CursorRole.Pointer,info.DefaultColor,128)));
            if(windowsCursors.Count>0){
                try{
                    var first=windowsCursors.ContainsKey(CursorRole.Pointer)?windowsCursors.First(p=>p.Key==CursorRole.Pointer):windowsCursors.First();
                    AddCursorTile("windows",Cropped(CursorArt.Load(first.Value,first.Key).Bitmap));
                }catch(Exception e){System.Diagnostics.Trace.WriteLine("Windows cursor preview: "+e.Message);windowsCursors.Clear();}
            }
            AddCursorTile("custom",PlusGlyph());
            var swatches=UI<Panel>("CursorSwatches");
            foreach(var pair in CursorArt.Colors){
                string key=pair.Key;
                var swatch=Choice(swatches,"Swatch",null,"CursorColour",key,()=>{cursorColor=key;if(!initializing&&!settingColor){userCursorColor=key;cursorSelectionRestored=true;}UpdateCursor();});
                swatch.Background=(Brush)new BrushConverter().ConvertFrom("#"+pair.Value);swatch.ToolTip=L(cursorColorNames[key]);
                AutomationProperties.SetName(swatch,L("Цвет: ")+L(cursorColorNames[key]));cursorSwatches[key]=swatch;
            }
            SelectionPill.Attach(roles,UI<FrameworkElement>("RolePill"),false);
            UI<Slider>("CursorSizeSlider").ValueChanged+=(s,e)=>{if(!initializing)cursorSelectionRestored=true;UpdateCursor();};
            UI<CheckBox>("RestoreCursorSwitch").Click+=(s,e)=>{if(On("RestoreCursorSwitch"))cursorTiles[KeepCursor].IsChecked=true;UpdateCursor();};
            UI<Image>("CursorSceneBefore").Source=BattleFrame();UI<Image>("CursorSceneAfter").Source=BattleFrame();
            var stage=UI<Grid>("CursorStage");
            stage.MouseMove+=(s,e)=>MoveTryCursor(e.GetPosition(stage));
            stage.MouseEnter+=(s,e)=>{if(cursorShown==null)return;stage.Cursor=Cursors.None;Visible("CursorLive",true);UI<Image>("CursorAfter").Opacity=0;MoveTryCursor(e.GetPosition(stage));};
            stage.MouseLeave+=(s,e)=>{stage.Cursor=null;Visible("CursorLive",false);UI<Image>("CursorAfter").Opacity=1;};

            int size=selection==null?100:selection.CursorSize;
            UI<Slider>("CursorSizeSlider").Value=Engine.IsCursorSize(size)?size:100;
            if(selection!=null&&selection.CursorColor!=null&&cursorSwatches.ContainsKey(selection.CursorColor)){
                cursorColor=selection.CursorColor;if(selection.CursorColorChosen)userCursorColor=selection.CursorColor;
            }
            cursorRoles[FileOf(CursorRole.Pointer)].IsChecked=true;
            string chosen=selection==null?KeepCursor:selection.CursorChoice??(selection.Cursor=="original"?null:selection.Cursor)??KeepCursor;
            if(!cursorTiles.ContainsKey(chosen))chosen=KeepCursor;
            cursorSelectionRestored=selection!=null;
            cursorTiles[chosen].IsChecked=true;
            // a pending "restore" survives a language switch
            if(selection!=null&&selection.Cursor=="original")UI<CheckBox>("RestoreCursorSwitch").IsChecked=true;
        }
        bool settingColor;

        void AddCursorTile(string id,BitmapSource art) {
            var tile=Choice(UI<Panel>("CursorTiles"),"CursorTile",CursorTitle(id),"CursorSet",id,()=>SelectCursor(id));
            tile.Tag=art;tile.ToolTip=CursorTitle(id);cursorTiles[id]=tile;
        }

        void ReadWindowsCursors() {
            try{
                var files=CursorArt.WindowsSchemeFiles();if(files.Count==0)return;
                windowsCursors=files;cursorCacheKey=null;
                foreach(var key in cursorImages.Keys.OfType<string>().ToArray())cursorImages.Remove(key);
            }catch(Exception e){System.Diagnostics.Trace.WriteLine("Windows cursors: "+e.Message);}
        }
        public void SelectCursor(string id) {
            if(!cursorTiles.ContainsKey(id))return;
            if(cursorTiles[id].IsChecked!=true){cursorTiles[id].IsChecked=true;return;}
            cursorChoice=id;Text("CursorStatus","");
            if(!initializing)cursorSelectionRestored=true;
            if(id=="windows"&&!initializing)ReadWindowsCursors();
            if(id!=KeepCursor)UI<CheckBox>("RestoreCursorSwitch").IsChecked=false;
            var info=SetInfo(id);
            if(info!=null)cursorColor=info.Tintable&&userCursorColor!=null?userCursorColor:info.DefaultColor;
            if(cursorSwatches.ContainsKey(cursorColor)&&cursorSwatches[cursorColor].IsChecked!=true){settingColor=true;cursorSwatches[cursorColor].IsChecked=true;settingColor=false;}
            BuildCursorFiles();
            UpdateCursor();
        }

        // Called after the game folder has been read.
        void ShowInstalledCursor(PackStatus status) {
            cursorInGame=status.CursorInstalled;
            Reveal.Set(UI<FrameworkElement>("CursorRestoreRow"),status.CursorInstalled,!initializing);
            if(!status.CursorInstalled)UI<CheckBox>("RestoreCursorSwitch").IsChecked=false;
            // Without saved choices, start from what the game has now.
            if(!cursorSelectionRestored&&status.Cursor!=null&&SetInfo(status.Cursor)!=null){
                cursorSelectionRestored=true;if(SetInfo(status.Cursor).Tintable)userCursorColor=status.CursorColor;
                if(Engine.IsCursorSize(status.CursorSize))UI<Slider>("CursorSizeSlider").Value=status.CursorSize;
                SelectCursor(status.Cursor);
            }else{BuildCursorFiles();UpdateCursor();}
        }

        // The pictures behind "own" and "from Windows", per role.
        CursorImage CursorFor(CursorRole role) {
            CursorImage image;
            if(cursorChoice=="windows"){
                string file;if(!windowsCursors.TryGetValue(role,out file))return null;
                if(!cursorImages.TryGetValue(file+"|"+role,out image))cursorImages[file+"|"+role]=image=CursorArt.Load(file,role);
                return image;
            }
            CursorSource source;
            if(!cursorSources.TryGetValue(FileOf(role),out source))return null;
            if(!cursorImages.TryGetValue(source,out image))cursorImages[source]=image=new CursorImage{Bitmap=Decode(source.Png),Hotspot=new Point(source.HotX,source.HotY)};
            return image;
        }
        // Some HUDs come with cursors of their own, for some or all of the roles.
        bool LayoutHasCursor(string layout,CursorRole role) {return layout!=null&&File.Exists(engine.Payload(@"layouts\"+layout+@"\textures\"+FileOf(role)));}
        bool HudProvides(CursorRole role) {return On("HudSwitch")&&LayoutHasCursor(Layout,role);}
        bool HudBringsCursors {get{return CursorArt.Roles.Any(HudProvides);}}
        // Their textures are block-compressed, so the installer ships ready previews of them.
        BitmapSource HudCursorArt(string layout,CursorRole role) {
            string file=Path.Combine(assets,"hud_cursor_"+layout+"_"+Path.GetFileNameWithoutExtension(FileOf(role))+".png");
            return LayoutHasCursor(layout,role)&&File.Exists(file)?Bitmap(file):null;
        }
        // A custom cursor already in the game: only the textures this installer wrote can be read back.
        BitmapSource InstalledCursorArt(CursorRole role) {
            if(!cursorInGame||String.IsNullOrEmpty(game))return null;
            try{return CursorArt.FromDds(File.ReadAllBytes(Path.Combine(game,@"data\ui\textures",FileOf(role))));}
            catch(Exception e){System.Diagnostics.Trace.WriteLine("Installed cursor preview: "+e.Message);return null;}
        }
        BitmapSource UntouchedCursor(CursorRole role,out string label) {
            label=L("Не меняется");
            if(On("RestoreCursorSwitch"))return null;
            if(cursorChoice==KeepCursor){var installed=InstalledCursorArt(role);if(installed!=null){label=L("Уже стоит в игре");return installed;}}
            if(HudProvides(role)){label=String.Format(L("От HUD «{0}»"),L(layoutNames[Layout]));return HudCursorArt(Layout,role);}
            return !On("HudSwitch")&&Installed!=null?HudCursorArt(Installed.Layout,role):null;
        }

        // The 64x64 texture the game will get for a role, or null when the role stays as the game has it.
        BitmapSource CursorTexture(CursorRole role) {
            if(cursorChoice==KeepCursor)return null;
            if(SetInfo(cursorChoice)!=null)return CursorArt.RenderStock(cursorChoice,role,cursorColor,CursorPercent);
            var image=CursorFor(role);
            return image==null?null:CursorArt.Compose(image,role,CursorPercent);
        }

        Dictionary<string,byte[]> CursorTextures() {
            if(cursorChoice==KeepCursor)return null;
            string key=cursorChoice+"|"+cursorColor+"|"+CursorPercent+"|"+(cursorChoice=="windows"?String.Join(";",windowsCursors.Values):"")+"|"+String.Join(";",cursorSources.OrderBy(p=>p.Key).Select(p=>p.Key+":"+p.Value.Png.Length+":"+p.Value.Png.GetHashCode()+":"+p.Value.HotX+","+p.Value.HotY));
            if(key==cursorCacheKey)return cursorCache;
            var result=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach(var role in CursorArt.Roles){
                try{
                    var texture=CursorTexture(role);
                    if(texture!=null)result[FileOf(role)]=CursorArt.ToDds(texture);
                }catch(Exception e){Text("CursorStatus",L(RoleTitles[Array.IndexOf(CursorArt.Roles,role)])+": "+L("Не удалось открыть курсор. ")+L(e.Message));}
            }
            cursorCacheKey=key;cursorCache=result.Count==0?null:result;
            return cursorCache;
        }

        // What "Install" will do with the cursor files.
        void FillCursorOptions(Options o) {
            o.CursorColor=userCursorColor??cursorColor;o.CursorColorChosen=userCursorColor!=null;o.CursorSize=CursorPercent;o.CursorChoice=cursorChoice;
            o.CursorSources=cursorSources.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.OrdinalIgnoreCase);
            if(On("RestoreCursorSwitch")){o.Cursor="original";return;}
            var textures=CursorTextures();
            if(textures!=null){o.Cursor=cursorChoice;o.CursorTextures=textures;}
        }

        void UpdateCursor() {
            if(cursorTiles.Count==0||cursorChoice==null)return;
            Text("CursorSizeValue",CursorPercent+"%");
            var info=SetInfo(cursorChoice);bool animate=!initializing;
            Reveal.Set(UI<FrameworkElement>("CursorColourRow"),info!=null&&info.Tintable,animate);
            Reveal.Set(UI<FrameworkElement>("CursorSizeRow"),cursorChoice!=KeepCursor,animate);
            Reveal.Set(UI<FrameworkElement>("CursorFiles"),cursorChoice=="custom"||cursorChoice=="windows",animate);
            Text("CursorNote",On("RestoreCursorSwitch")?L("Вернутся курсоры, что были до установки"):
                cursorChoice==KeepCursor?(cursorInGame?L("Останется курсор, который уже стоит в игре"):HudBringsCursors?String.Format(L("HUD «{0}» поставит свои курсоры"),L(layoutNames[Layout])):L("Курсоры игры не меняются")):
                cursorChoice=="windows"?L("Те же, что сейчас в Windows"):
                cursorChoice=="custom"?(cursorSources.Count==0?L("Выбери картинку хотя бы для указателя"):L("Свои картинки; пустые роли останутся из игры")):
                L("Указатель, ссылка и камера в одном стиле"));
            UpdateCursorPreview();
            UpdateSummary();
        }

        void UpdateCursorPreview() {
            if(cursorTiles.Count==0)return;
            var before=CursorArt.RenderGameDefault(cursorRole);
            Place(UI<Image>("CursorBefore"),before,CursorArt.GameHotspot(cursorRole));
            BitmapSource after=null;
            try{after=On("RestoreCursorSwitch")?null:CursorTexture(cursorRole);}
            catch(Exception e){Text("CursorStatus",L("Не удалось открыть курсор. ")+L(e.Message));}
            string label=null;var untouched=after==null?UntouchedCursor(cursorRole,out label):null;
            cursorShown=after??untouched??before;cursorShownSpot=CursorArt.GameHotspot(cursorRole);
            Place(UI<Image>("CursorAfter"),cursorShown,cursorShownSpot);
            UI<Image>("CursorLive").Source=cursorShown;
            Text("CursorAfterLabel",after!=null?CursorTitle(cursorChoice)+" · "+CursorPercent+"%":label??L("Не меняется"));
        }
        // The art grows down and right from its click point, so centre what is visible, not the canvas.
        static void Place(Image image,BitmapSource texture,Point hotspot) {
            image.Source=texture;
            var box=OpaqueBounds(texture);
            image.RenderTransform=new TranslateTransform(Math.Round(32-(box.X+box.Width/2.0)),Math.Round(32-(box.Y+box.Height/2.0)));
        }
        void MoveTryCursor(Point at) {
            var live=UI<Image>("CursorLive");
            Canvas.SetLeft(live,at.X-cursorShownSpot.X);Canvas.SetTop(live,at.Y-cursorShownSpot.Y);
        }

        // ---- own files ----
        void BuildCursorFiles() {
            var rows=UI<StackPanel>("CursorFileRows");
            var focused=Keyboard.FocusedElement as Button;string focusId=focused!=null&&focused.IsDescendantOf(rows)?AutomationProperties.GetAutomationId(focused):null;
            if(cursorChoice!="custom"&&cursorChoice!="windows")return;
            rows.Children.Clear();
            bool windows=cursorChoice=="windows";
            Text("CursorFilesTitle",L(windows?"Из схемы Windows":"Свои файлы"));
            Text("CursorFilesNote",windows?L("Берётся то, что выбрано в Windows сейчас. Анимированные курсоры попадут в игру первым кадром."):
                L("PNG с прозрачностью, CUR, ANI или ICO. Точка клика — то место картинки, которым ты целишься."));
            for(int i=0;i<CursorArt.Roles.Length;i++){
                var role=CursorArt.Roles[i];string file=FileOf(role);
                if(i>0)rows.Children.Add(new Border{Style=(Style)Window.FindResource("RowLine")});
                var row=new Grid{Margin=new Thickness(12,8,12,8)};
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});row.ColumnDefinitions.Add(new ColumnDefinition());
                var picture=new Image{Width=28,Height=28};
                row.Children.Add(new Border{Width=40,Height=40,CornerRadius=new CornerRadius(8),Background=(Brush)Window.FindResource("Well"),Child=picture,VerticalAlignment=VerticalAlignment.Top});
                string name=null;bool has=false;
                try{
                    var image=CursorFor(role);
                    if(image!=null){picture.Source=Cropped(image.Bitmap);has=true;
                        name=windows?Path.GetFileName(windowsCursors[role]):(cursorFileNames.ContainsKey(file)?cursorFileNames[file]:L("Сохранённая картинка"));}
                }catch(Exception e){name=L("Не удалось открыть курсор. ")+L(e.Message);}
                var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};Grid.SetColumn(text,1);row.Children.Add(text);
                text.Children.Add(new TextBlock{Text=L(RoleTitles[i]),Style=(Style)Window.FindResource("RowTitle")});
                text.Children.Add(new TextBlock{Text=name??L(HudProvides(role)?"Не выбрано — будет от HUD":"Не выбрано — останется из игры"),Style=(Style)Window.FindResource("RowNote"),TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=L(RoleNotes[i])});
                if(!windows){
                    var actions=new WrapPanel{Margin=new Thickness(0,6,0,0)};text.Children.Add(actions);
                    actions.Children.Add(RowButton(L("Выбрать файл…"),"CursorChoose-"+i,()=>ChooseCursorFile(role)));
                    if(has){
                        actions.Children.Add(RowButton(L("Точка клика"),"CursorSpot-"+i,()=>EditHotspot(role)));
                        actions.Children.Add(RowButton(L("Убрать"),"CursorClear-"+i,()=>ClearCursorFile(role)));
                    }
                }
                rows.Children.Add(row);
            }
            if(focusId!=null)Window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(()=>{
                var again=Descendants(rows).OfType<Button>().FirstOrDefault(b=>AutomationProperties.GetAutomationId(b)==focusId);if(again!=null)again.Focus();}));
        }
        static IEnumerable<DependencyObject> Descendants(DependencyObject root) {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);yield return child;foreach(var deeper in Descendants(child))yield return deeper;}
        }
        Button RowButton(string text,string id,Action action) {
            var button=new Button{Content=text,Style=(Style)Window.FindResource("Small"),Margin=new Thickness(0,0,5,4)};
            AutomationProperties.SetAutomationId(button,id);button.Click+=(s,e)=>action();return button;
        }
        void ChooseCursorFile(CursorRole role) {
            var dialog=new OpenFileDialog{Title=L(RoleTitles[Array.IndexOf(CursorArt.Roles,role)]),Filter="PNG, CUR, ANI, ICO|*.png;*.cur;*.ani;*.ico",CheckFileExists=true};
            if(dialog.ShowDialog(Window)!=true)return;
            if(!SetCursorFile(role,dialog.FileName))return;
            // A cursor file carries its own click point; a picture needs it confirmed.
            string ext=Path.GetExtension(dialog.FileName).ToLowerInvariant();
            if((ext!=".cur"&&ext!=".ani")||CursorArt.ClippedFraction(CursorFor(role),role)>0.02)EditHotspot(role);
        }
        public bool SetCursorFile(CursorRole role,string path) {
            try{
                var image=Reduced(CursorArt.Load(path,role),256);
                // The camera hand is drawn from its corner; a centred "move" click point would cut it apart.
                if(role==CursorRole.Pan)image.Hotspot=CursorArt.AutoHotspot(image.Bitmap,role);
                cursorSources[FileOf(role)]=new CursorSource{Png=Encode(image.Bitmap),HotX=image.Hotspot.X,HotY=image.Hotspot.Y};
                cursorFileNames[FileOf(role)]=Path.GetFileName(path);
                cursorRoles[FileOf(role)].IsChecked=true;
                SelectCursor("custom");Text("CursorStatus","");return true;
            }catch(Exception e){Text("CursorStatus",L("Не удалось открыть курсор. ")+L(e.Message));return false;}
        }
        public void ClearCursorFile(CursorRole role) {
            cursorSources.Remove(FileOf(role));cursorFileNames.Remove(FileOf(role));BuildCursorFiles();UpdateCursor();
        }
        void EditHotspot(CursorRole role) {
            var image=CursorFor(role);if(image==null)return;
            var dialog=new CursorHotspotDialog(Window,image,role,lang=="en",CursorPercent,BattleFrame());
            if(dialog.ShowDialog()!=true)return;
            var source=cursorSources[FileOf(role)];
            cursorSources[FileOf(role)]=new CursorSource{Png=source.Png,HotX=dialog.Hotspot.X,HotY=dialog.Hotspot.Y};
            cursorCacheKey=null;BuildCursorFiles();UpdateCursor();
        }

        // ---- bitmaps ----
        static CursorImage Reduced(CursorImage image,int side) {
            int width=image.Bitmap.PixelWidth,height=image.Bitmap.PixelHeight;
            if(width<=side&&height<=side)return image;
            double scale=side/(double)Math.Max(width,height);
            int w=Math.Max(1,(int)Math.Round(width*scale)),h=Math.Max(1,(int)Math.Round(height*scale));
            var visual=new DrawingVisual();RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
            using(var dc=visual.RenderOpen())dc.DrawImage(image.Bitmap,new Rect(0,0,w,h));
            var small=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);small.Render(visual);
            var copy=new FormatConvertedBitmap(small,PixelFormats.Bgra32,null,0);copy.Freeze();
            return new CursorImage{Bitmap=copy,Hotspot=new Point(Math.Min(copy.PixelWidth-1,image.Hotspot.X*scale),Math.Min(copy.PixelHeight-1,image.Hotspot.Y*scale))};
        }
        static byte[] Encode(BitmapSource bitmap) {
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var memory=new MemoryStream()){encoder.Save(memory);return memory.ToArray();}
        }
        static BitmapSource Decode(byte[] png) {
            using(var memory=new MemoryStream(png,false)){
                var frame=BitmapDecoder.Create(memory,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
                var copy=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);copy.Freeze();return copy;
            }
        }
        internal static Int32Rect OpaqueBounds(BitmapSource bitmap) {
            var source=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
            int width=source.PixelWidth,height=source.PixelHeight,stride=width*4;var px=new byte[stride*height];source.CopyPixels(px,stride,0);
            int left=width,top=height,right=-1,bottom=-1;
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)if(px[y*stride+x*4+3]>16){if(x<left)left=x;if(x>right)right=x;if(y<top)top=y;if(y>bottom)bottom=y;}
            return right<0?new Int32Rect(0,0,width,height):new Int32Rect(left,top,right-left+1,bottom-top+1);
        }
        // Tiles show the art centred, not the mostly empty cursor canvas.
        static BitmapSource Cropped(BitmapSource bitmap) {
            var box=OpaqueBounds(bitmap);var crop=new CroppedBitmap(bitmap,box);crop.Freeze();
            int side=(int)Math.Ceiling(Math.Max(box.Width,box.Height)*1.12);
            var visual=new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
            using(var dc=visual.RenderOpen())dc.DrawImage(crop,new Rect((side-box.Width)/2.0,(side-box.Height)/2.0,box.Width,box.Height));
            var result=new RenderTargetBitmap(side,side,96,96,PixelFormats.Pbgra32);result.Render(visual);result.Freeze();return result;
        }
        static BitmapSource PlusGlyph() {
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()){
                var pen=new Pen(new SolidColorBrush(Color.FromRgb(235,235,240)),5){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                dc.DrawLine(pen,new Point(46,26),new Point(46,66));dc.DrawLine(pen,new Point(26,46),new Point(66,46));
            }
            var result=new RenderTargetBitmap(92,92,96,96,PixelFormats.Pbgra32);result.Render(visual);result.Freeze();return result;
        }
    }
}
