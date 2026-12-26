using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

namespace FortsSetup {
    internal class LibrarySheet:SheetView {
        internal readonly StackPanel ContentRows=new StackPanel();
        public LibrarySheet(Window owner,string title,string hint,string close):base(owner){
            Width=640;
            var body=Layout(title,hint,close);
            body.Children.Add(new ScrollViewer{Style=Sheet.Style(owner,"InnerScroll"),MaxHeight=Math.Max(230,Math.Min(530,owner.ActualHeight-200)),Content=ContentRows});
            ContentRows.Margin=new Thickness(0,0,14,0);
        }
    }
    public sealed partial class WindowController {
        readonly StudioStore studio;
        bool tracking,restoring,scheduled,applyProfile,light,appliedOnLastRun;
        bool preserveTracking;
        Options baseline,latest;
        readonly List<Options> undo=new List<Options>();
        static string CursorArtKey(Options o){
            return o.CursorSources==null?"":String.Join(",",o.CursorSources.Select(p=>p.Key+p.Value.Png.GetHashCode()+"/"+p.Value.HotX+"/"+p.Value.HotY+"/"+p.Value.CenteredPan));
        }
        static string Signature(Options o){
            return String.Join("|",new[]{HudKey(o),o.Layout,o.ClickThrough.ToString(),o.Skin,CrossKey(o),o.CrosshairChoice,o.Size.ToString(),o.ColorChoice,o.CursorChoice,o.Cursor,o.CursorColor,o.CursorSize.ToString(),o.SkipIntro.ToString(),
                String.Join(",",o.Timers.Values),String.Join(",",o.Icons.Values),String.Join(",",o.IconSizes.Values),o.BackgroundLogo.ToString(),o.RestoreBackground.ToString(),
                o.MenuBackground==null?"":o.MenuBackground.GetHashCode().ToString(),o.ScreensBackground==null?"":o.ScreensBackground.GetHashCode().ToString(),
                CursorArtKey(o)});
        }
        void StartTracking(){
            if(baseline==null||!preserveTracking){
                baseline=Selection();undo.Clear();acceptedSteps.Clear();applyProfile=false;
            }
            latest=Selection();tracking=true;preserveTracking=false;UpdateSummary();
        }
        void Track(){
            if(!tracking||restoring||busy||Page=="WorkPage"||scheduled)return;
            scheduled=true;
            Window.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
                scheduled=false;
                if(tracking&&!busy&&!restoring&&Mouse.LeftButton!=MouseButtonState.Pressed)Checkpoint();
            }));
        }
        void Checkpoint(){
            if(!tracking||restoring||busy||Page=="WorkPage")return;
            var now=Selection();
            if(latest!=null&&Signature(latest)!=Signature(now)){
                undo.Add(latest);if(undo.Count>32)undo.RemoveAt(0);latest=now;
            }
            UI<Button>("UndoBtn").IsEnabled=undo.Count>0;
        }
        internal void Undo(){
            Checkpoint();if(undo.Count==0||busy)return;
            int index=undo.Count-1;var prior=undo[index];undo.RemoveAt(index);applyProfile=false;LoadSelection(prior,UI<Viewbox>("LiveHost").Visibility==Visibility.Visible);latest=Selection();Checkpoint();
        }
        internal void LoadSelection(Options o,bool preview=true){
            restoring=true;
            try{
                SelectLayout(o.Layout);
                customization=o.Customization==null?new HudCustomization{Background=o.Layout=="tactical"?100:0}:o.Customization.Clone();customizationChosen=o.Customization!=null;
                UI<CheckBox>("HudSwitch").IsChecked=o.Hud&&UI<CheckBox>("HudSwitch").IsEnabled;
                skins[o.Skin].IsChecked=true;UI<CheckBox>("ClickThroughSwitch").IsChecked=o.ClickThrough;
                UI<CheckBox>("CrossSwitch").IsChecked=o.Crosshair!=null;
                var cid=o.CrosshairChoice??o.Crosshair??"cross";
                tiles[tiles.ContainsKey(cid)?cid:"cross"].IsChecked=true;
                swatches[o.ColorChoice??o.Color].IsChecked=true;
                UI<Slider>("SizeSlider").Value=o.Size;
                foreach(string id in Engine.IconIds){
                    iconSliders[id].Value=o.Icons.ContainsKey(id)?o.Icons[id]:100;
                    iconSizeSliders[id].Value=o.IconSizes.ContainsKey(id)?o.IconSizes[id]:100;
                }
                SetTimer("ReloadTimer",100);SetTimer("BuildTimer",100);SetTimers(o.Timers);
                UI<CheckBox>("IntroSwitch").IsChecked=o.SkipIntro==true;
                cursorCacheKey=null;cursorImages.Clear();cursorSources.Clear();cursorFileNames.Clear();
                if(o.CursorSources!=null)foreach(var p in o.CursorSources)cursorSources[p.Key]=p.Value;
                userCursorColor=o.CursorColorChosen?o.CursorColor:null;
                cursorColor=o.CursorColor;UI<Slider>("CursorSizeSlider").Value=o.CursorSize;
                var choice=o.CursorChoice??o.Cursor??KeepCursor;SelectCursor(cursorTiles.ContainsKey(choice)?choice:KeepCursor);
                UI<CheckBox>("RestoreCursorSwitch").IsChecked=o.Cursor=="original"&&cursorInGame;
                UI<CheckBox>("BackgroundLogoSwitch").IsChecked=o.BackgroundLogo;
                SetBackground(false,o.MenuBackground,o.MenuBackground==null?null:L("Выбранное изображение"));
                SetBackground(true,o.ScreensBackground,o.ScreensBackground==null?null:L("Выбранное изображение"));
                menuSource=o.MenuBackgroundSource??o.MenuBackground;screensSource=o.ScreensBackgroundSource??o.ScreensBackground;
                menuCrop=ReadCrop(o.MenuCrop);screensCrop=ReadCrop(o.ScreensCrop);
                UI<CheckBox>("RestoreBackgroundSwitch").IsChecked=o.RestoreBackground;
                UpdateCross();UpdateCursor();UpdateSummary();
                if(preview&&customizationChosen)ShowLive();
                else {Visible("LiveHost",false);ShowShot(shotIndex);}
            }finally{restoring=false;}
        }
        Button StudioButton(string title,Action click,bool primary=false){
            var b=new Button{Content=title,Style=Sheet.Style(Window,primary?"Primary":"Secondary"),Height=35,Margin=new Thickness(0,0,8,0)};
            b.Click+=(s,e)=>click();return b;
        }
        internal void Library(bool history=false){
            var panel=new LibrarySheet(Window,history?T("История установок","Install history"):T("Профили","Profiles"),
                history?T("Последние 25 операций на этом компьютере.","Last 25 operations on this computer."):
                T("Профиль загрузит все настройки, включая фоны. На последнем шаге можно проверить состав установки.","Profiles include backgrounds. You can review your selection on the last step."),L("Закрыть"));
            var rows=panel.ContentRows.Children;
            if(history){
                foreach(string record in studio.State.Log.DefaultIfEmpty(T("Пока нет установок","No installations yet"))){
                    var line=new TextBlock{Text=record,TextWrapping=TextWrapping.Wrap,LineHeight=20};
                    var group=Sheet.Group(Window,line,new Thickness(16,12,16,12));group.Margin=new Thickness(0,0,0,8);rows.Add(group);
                }
                panel.Show();return;
            }
            var input=new TextBox{Height=36,MaxLength=60,Padding=new Thickness(10,6,10,6),Foreground=Sheet.Res(Window,"Label"),Background=Sheet.Res(Window,"Elevated"),BorderBrush=Sheet.Res(Window,"Hairline"),VerticalContentAlignment=VerticalAlignment.Center};
            AutomationProperties.SetName(input,T("Имя профиля","Profile name"));
            var message=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Sheet.Res(Window,"SecondaryText"),Margin=new Thickness(0,10,0,8)};
            message.Visibility=Visibility.Collapsed;
            Action<string> notify=t=>{message.Visibility=Visibility.Visible;message.Text=t;};
            var saved=new StackPanel{Margin=new Thickness(0,12,0,0)};Action refresh=null;
            Action<Action> safe=action=>{try{action();}catch(Exception ex){notify(T("Не удалось выполнить операцию. ","Operation failed. ")+ex.Message);}};
            Action<string> load=file=>safe(()=>{
                Options o=studio.Import(file);Checkpoint();LoadSelection(o);applyProfile=true;UpdateSummary();Checkpoint();panel.Close();GoTo("HudPage");
            });
            refresh=()=>{
                saved.Children.Clear();
                foreach(string entry in studio.Names()){
                    string name=entry,path=studio.PathFor(name);
                    var row=new DockPanel{Margin=new Thickness(0,5,0,5)};
                    var open=StudioButton(T("Выбрать","Load"),()=>load(path));DockPanel.SetDock(open,Dock.Right);row.Children.Add(open);
                    var export=StudioButton(T("Экспорт","Export"),()=>safe(()=>{
                        var dialog=new SaveFileDialog{FileName=name,Filter="Forts Setup|*.fortsprofile",DefaultExt=".fortsprofile"};
                        if(dialog.ShowDialog(Window)==true)File.Copy(path,dialog.FileName,true);
                    }));DockPanel.SetDock(export,Dock.Right);row.Children.Add(export);
                    row.Children.Add(new TextBlock{Text=name,ToolTip=name,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,10,0)});
                    saved.Children.Add(row);
                }
            };
            var form=new DockPanel();
            var save=StudioButton(T("Сохранить","Save"),()=>safe(()=>{
                if(String.IsNullOrWhiteSpace(input.Text)){notify(T("Введи название профиля.","Enter a profile name."));return;}
                studio.Save();string file=studio.PathFor(input.Text);
                if(File.Exists(file)&&MessageBox.Show(Window,T("Обновить этот профиль?","Update this profile?"),input.Text,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                studio.Export(file,Selection());notify(T("Профиль сохранён","Profile saved"));input.Clear();refresh();
            }),true);
            DockPanel.SetDock(save,Dock.Right);form.Children.Add(save);
            var import=StudioButton(T("Импорт…","Import…"),()=>{
                var dialog=new OpenFileDialog{Filter="Forts Setup|*.fortsprofile"};
                if(dialog.ShowDialog(Window)==true){input.Text=Path.GetFileNameWithoutExtension(dialog.FileName);load(dialog.FileName);}
            });DockPanel.SetDock(import,Dock.Right);form.Children.Add(import);input.Margin=new Thickness(0,0,10,0);form.Children.Add(input);
            rows.Add(Sheet.Caption(Window,T("Название профиля","Profile name"),new Thickness(0,0,0,7)));rows.Add(form);rows.Add(message);rows.Add(saved);
            rows.Add(new TextBlock{Text=T("Экспорт включает выбранные изображения и собственные курсоры. При импорте проверь выбор и сохрани его под своим именем.","Exports include your selected images and custom cursors. Review imported choices and save under a new name."),Foreground=Sheet.Res(Window,"SecondaryText"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)});
            refresh();panel.Show();
        }
        void Favorites(bool pointer){
            var map=pointer?cursorTiles:tiles;
            var panel=new LibrarySheet(Window,T("Избранное","Favorites")+" · "+L(pointer?"Курсор":"Прицел"),T("Звезда добавляет в избранное. Нажми на название, чтобы выбрать.","Star an item to pin it. Click its name to select."),L("Закрыть"));
            var rows=panel.ContentRows.Children;string prefix=pointer?"cursor/":"aim/";
            Action fill=null;
            fill=()=>{
                rows.Clear();
                foreach(var pair in map.OrderByDescending(p=>studio.State.Stars.Contains(prefix+p.Key))){
                    string id=pair.Key,key=prefix+id,label=pointer?CursorTitle(id):L(crossNames[id]);
                    var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
                    var star=StudioButton(studio.State.Stars.Contains(key)?"★":"☆",()=>{
                        if(!studio.State.Stars.Remove(key))studio.State.Stars.Add(key);
                        SaveStudio();fill();
                    });star.FontSize=20;star.Foreground=Sheet.Res(Window,"Accent");AutomationProperties.SetName(star,T("Избранное · ","Favorite · ")+label);row.Children.Add(star);
                    row.Children.Add(new Image{Source=pair.Value.Tag as ImageSource,Width=32,Height=32,Margin=new Thickness(6,0,16,0)});
                    var choice=StudioButton(label,()=>{if(!pointer)UI<CheckBox>("CrossSwitch").IsChecked=true;map[id].IsChecked=true;UpdateCross();panel.Close();});
                    row.Children.Add(choice);rows.Add(row);
                }
            };fill();panel.Show();
        }
        void SaveStudio(){try{studio.Save();}catch(Exception ex){MessageBox.Show(Window,ex.Message,"Forts Setup");}}
        void SetupStudio(){
            var frame=UI<Border>("HudFrame");
            frame.SizeChanged+=(s,e)=>frame.Clip=new RectangleGeometry(new Rect(frame.RenderSize),16,16);
            UI<Button>("LibraryBtn").Content=T("Профили","Profiles");
            UI<Button>("LibraryBtn").Click+=(s,e)=>Library();
            UI<Button>("HistoryBtn").Content=T("История","History");
            UI<Button>("HistoryBtn").Click+=(s,e)=>Library(true);
            UI<Button>("UndoBtn").Content=T("↶  Отменить","↶  Undo");UI<Button>("UndoBtn").ToolTip="Ctrl+Z";
            UI<Button>("UndoBtn").Click+=(s,e)=>Undo();
            UI<Button>("LaunchBtn").Content=T("Запустить Forts","Launch Forts");
            UI<Button>("ZoomLight").ToolTip=T("Развернуть или восстановить","Maximize or restore");
            UI<Button>("ZoomLight").Click+=(s,e)=>Window.WindowState=Window.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
            UI<Button>("LiveBtn").ToolTip=T("Удерживай пробел для сравнения","Hold Space to compare");
            UI<Button>("LiveBtn").Content=T("Мой HUD","My HUD");UI<Button>("LiveBtn").Click+=(s,e)=>{
                if(UI<Viewbox>("LiveHost").IsVisible)ShowShot(shotIndex);else ShowLive();
            };
            foreach(string id in new[]{"CrossStars","CursorStars"}){
                bool pointer=id=="CursorStars";var star=UI<Button>(id);star.Content=T("★  Избранное","★  Favorites");star.Click+=(s,e)=>Favorites(pointer);
            }
            var theme=UI<Button>("ThemeBtn");theme.Content=studio.State.Theme=="light"?"☀":studio.State.Theme=="dark"?"☾":"◐";
            theme.ToolTip=T("Тема · ","Theme · ")+(studio.State.Theme=="light"?T("Светлая","Light"):studio.State.Theme=="dark"?T("Тёмная","Dark"):T("Системная","System"));
            theme.Click+=(s,e)=>{
                var panel=new LibrarySheet(Window,T("Оформление","Appearance"),T("Системная тема учитывает оформление Windows при запуске.","System follows Windows appearance at startup."),L("Закрыть"));
                foreach(string id in new[]{"auto","dark","light"}){
                    var key=id;var button=StudioButton((id==studio.State.Theme?"✓   ":"")+(id=="auto"?T("Системная","System"):id=="dark"?T("Тёмная","Dark"):T("Светлая","Light")),()=>{
                        panel.Close();studio.State.Theme=key;SaveStudio();SwitchLanguage(lang);
                    });button.Margin=new Thickness(0,4,0,4);panel.ContentRows.Children.Add(button);
                }
                panel.Show();
            };
            Window.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent,new MouseButtonEventHandler((s,e)=>Window.Dispatcher.BeginInvoke(new Action(Checkpoint))),true);
            Window.PreviewKeyDown+=(s,e)=>{
                if(SheetView.OpenSheets(Window).Any()||busy||Page=="WorkPage")return;
                if(e.Key==Key.Z&&Keyboard.Modifiers==ModifierKeys.Control){Undo();e.Handled=true;}
                if(e.Key==Key.Space&&Page=="HudPage"&&!(Keyboard.FocusedElement is TextBoxBase)){
                    if(!e.IsRepeat&&!comparing)CompareHud(true);e.Handled=true;
                }
            };
            Window.PreviewKeyUp+=(s,e)=>{if(e.Key==Key.Space&&comparing){CompareHud(false);e.Handled=true;}};
            Window.Deactivated+=(s,e)=>CompareHud(false);
            Window.SizeChanged+=(s,e)=>{
                double factor=Math.Max(.65,Math.Min(Window.ActualWidth/1200,Math.Max(1,Window.ActualHeight/814)));
                var shell=UI<Grid>("Shell");shell.LayoutTransform=new ScaleTransform(factor,factor);
                UI<Grid>("AppLayer").MaxWidth=1200;
            };
            UI<CheckBox>("ClickThroughSwitch").Click+=(s,e)=>UpdateSummary();
            Window.AllowDrop=true;
            Window.PreviewDragOver+=(s,e)=>{e.Effects=CanDrop()&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
            Window.PreviewDrop+=(s,e)=>{
                e.Handled=true;if(!CanDrop())return;var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(paths==null||paths.Length!=1)return;
                if(Page=="CursorPage"){
                    if(SetCursorFile(cursorRole,paths[0])&&Path.GetExtension(paths[0]).ToLowerInvariant()!=".dds")EditHotspot(cursorRole);
                }else{
                    var block=UI<FrameworkElement>("ScreensDrop");var point=e.GetPosition(block);
                    bool screens=new Rect(block.RenderSize).Contains(point);
                    try{var data=BackgroundImage.Encode(paths[0]);var crop=new BackgroundCropDialog(Window,data,lang=="en");if(crop.ShowDialog()!=true)return;
                        SetBackground(screens,data,Path.GetFileName(paths[0]));if(!crop.UseOriginal)ApplyBackgroundCrop(screens,crop.Frame);Text("BackgroundStatus","");}
                    catch(Exception ex){Text("BackgroundStatus",ex.Message);}
                }
            };
        }
        bool CanDrop(){return !busy&&(Page=="BackgroundPage"||Page=="CursorPage")&&!SheetView.OpenSheets(Window).Any();}
    }
}
