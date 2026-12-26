using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace FortsSetup {
    internal sealed class Change {
        public string Name, Detail, Page;
        public Action<Options> Apply;
        public bool Enabled;
    }

    internal sealed class ReviewSheet : SheetView {
        internal readonly Button Confirm;
        internal readonly List<Change> Changes;
        internal string EditPage;
        internal ReviewSheet(Window owner,bool en,List<Change> changes,bool restore=false):base(owner){
            Changes=changes;Width=584;
            var body=Layout(restore?(en?"Restore originals?":"Вернуть оригиналы?"):(en?"Review changes":"Проверка изменений"),
                restore?(en?"Externally modified files will be kept.":"Файлы, изменённые после установки, останутся на месте."):
                (en?"Select what to apply. Click a row to edit it.":"Отметь нужные пункты. Нажми на строку для настройки."),en?"Close":"Закрыть");
            body.RowDefinitions.Add(new RowDefinition());body.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var list=new StackPanel();
            var scroll=new ScrollViewer{Style=Sheet.Style(owner,"InnerScroll"),Content=list,MaxHeight=Math.Max(170,Math.Min(420,owner.ActualHeight-290))};
            body.Children.Add(scroll);
            var actions=new DockPanel{Margin=new Thickness(0,22,0,0)};Grid.SetRow(actions,1);body.Children.Add(actions);
            Confirm=new Button{Content=restore?(en?"Restore":"Вернуть оригинал"):(en?"Apply":"Применить"),Style=Sheet.Style(owner,"Primary"),Height=38,MinWidth=128};
            AutomationProperties.SetAutomationId(Confirm,"ApplyChanges");
            Confirm.Click+=(s,e)=>DialogResult=true;
            var cancel=new Button{Content=en?"Back":"Назад",Style=Sheet.Style(owner,"Secondary"),MinWidth=100,Height=38,Margin=new Thickness(0,0,10,0)};
            cancel.Click+=(s,e)=>Close();
            DockPanel.SetDock(Confirm,Dock.Right);actions.Children.Add(Confirm);DockPanel.SetDock(cancel,Dock.Right);actions.Children.Add(cancel);
            var count=Sheet.Caption(owner,"",new Thickness(0));count.VerticalAlignment=VerticalAlignment.Center;actions.Children.Add(count);
            Action update=()=>{int n=changes.Count(x=>x.Enabled);Confirm.IsEnabled=restore||n>0;count.Text=restore?"":(en?"Selected  ":"Выбрано  ")+n+" / "+changes.Count;};
            var extra=new StackPanel();
            bool compact=changes.Any(x=>x.Enabled);
            foreach(var change in changes){
                var item=change;
                var panel=new DockPanel{LastChildFill=true};
                var check=new CheckBox{Style=Sheet.Style(owner,"Switch"),IsChecked=item.Enabled,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(14,0,16,0)};
                AutomationProperties.SetName(check,item.Name);
                check.Click+=(s,e)=>{item.Enabled=check.IsChecked==true;update();};DockPanel.SetDock(check,Dock.Right);panel.Children.Add(check);
                var content=new Grid{Width=410,Margin=new Thickness(16,12,8,12)};
                content.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(176)});
                content.ColumnDefinitions.Add(new ColumnDefinition());
                var label=new TextBlock{Text=item.Name,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,16,0)};
                var detail=new TextBlock{Text=item.Detail,TextAlignment=TextAlignment.Right,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
                detail.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
                content.Children.Add(label);Grid.SetColumn(detail,1);content.Children.Add(detail);
                var edit=new Button{Style=Sheet.Style(owner,"Secondary"),Height=Double.NaN,MinHeight=54,Background=Brushes.Transparent,Padding=new Thickness(0),Content=content};
                AutomationProperties.SetName(edit,item.Name+" · "+item.Detail);
                edit.Click+=(s,e)=>{EditPage=item.Page;Close();};panel.Children.Add(edit);
                var box=Sheet.Group(owner,panel,new Thickness(0));box.Margin=new Thickness(3,5,10,5);(compact&&!item.Enabled?extra:list).Children.Add(box);
            }
            if(extra.Children.Count>0){
                var show=new Button{Content=en?"Show other options":"Остальные настройки",Style=Sheet.Style(owner,"Secondary"),Margin=new Thickness(3,5,10,5)};
                show.Click+=(s,e)=>{show.Visibility=Visibility.Collapsed;extra.Visibility=Visibility.Visible;};
                extra.Visibility=Visibility.Collapsed;list.Children.Add(show);list.Children.Add(extra);
            }
            update();
        }
    }

    public sealed partial class WindowController {
        string T(string ru,string en){return lang=="en"?en:ru;}
        string Flag(bool value){return value?L("Вкл."):L("Выкл.");}
        string ScaleLabel(int value){return value==0?L("Выкл."):value+"%";}
        string HudDetails(Options o){
            var v=o.Customization;
            var items=new List<string>{L(layoutNames[o.Layout])};
            if(o.Layout=="compact")items.Add(L(skinNames[o.Skin]));
            if(o.Cursor==null&&!cursorInGame&&HudBringsCursors)items.Add(T("Курсор от HUD","HUD pointer"));
            items.Add(o.ClickThrough?T("Клики сквозь HUD","Click through"):T("Блокировать клики","Block clicks"));
            if(v!=null){
                items.Add(L(v.Resources=="corner"?"Ресурсы справа внизу":"Ресурсы по центру"));
                if(o.Layout=="compact")items.Add(T("Вкладки","Tabs")+" "+Flag(v.Tabs));
                if(o.Layout=="tactical")items.Add(T("Карточки ","Cards ")+v.Cards+"% · "+T("фон ","panels ")+v.Background+"% · "+CustomizationDialog.ColourLabel(o.Layout,v,lang=="en")+" · "+T("индикаторы ","indicators ")+Flag(v.Indicators));
            }
            return String.Join(" · ",items);
        }
        static string HudKey(Options o){
            var v=o.Customization;
            return !o.Hud?"":o.Layout+"/"+o.Skin+"/"+o.ClickThrough+"/"+(v==null?"":v.Key+"/"+v.Hue+"/"+v.White);
        }
        static string CrossKey(Options o){return o.Crosshair==null?"":o.Crosshair+"/"+o.Color+"/"+o.Size;}
        static bool CursorDiff(Options o,Options b){
            return b==null||o.Cursor!=b.Cursor||o.CursorSize!=b.CursorSize||o.CursorColor!=b.CursorColor||o.Cursor=="custom"&&CursorArtKey(o)!=CursorArtKey(b);
        }
        internal List<Change> Pending(Options o){
            var list=new List<Change>();var a=Installed;
            if(a==null)return list;
            Action<string,string,string,bool,Action<Options>> add=(page,name,detail,enabled,action)=>list.Add(new Change{Page=page,Name=name,Detail=detail,Enabled=enabled,Apply=action});
            var b=baseline;
            bool hudChanged=b==null||HudKey(o)!=HudKey(b);
            bool crossChanged=b==null||CrossKey(o)!=CrossKey(b);
            bool cursorChanged=CursorDiff(o,b);
            if(o.Hud)add("HudPage","HUD",HudDetails(o),applyProfile||acceptedSteps.Contains("HudPage")||hudChanged,x=>{x.Hud=true;x.KeepCrosshair=true;x.KeepCursorArt=o.Cursor!=null;x.Layout=o.Layout;x.Skin=o.Skin;x.ClickThrough=o.ClickThrough;x.Customization=o.Customization;});
            if(o.Crosshair!=null)add("CrossPage",L("Прицел"),L(crossNames[o.Crosshair])+" · "+o.Size+"%"+(Engine.PreservesCrosshairColours(o.Crosshair)?"":" · "+L(colorNames[o.Color])),
                applyProfile||acceptedSteps.Contains("CrossPage")||crossChanged,x=>{x.Crosshair=o.Crosshair;x.Size=o.Size;x.Color=o.Color;});
            if(o.Cursor!=null)add("CursorPage",L("Курсор"),o.Cursor=="original"?L("Вернуть"):CursorTitle(o.Cursor)+" · "+o.CursorSize+"%"+(cursorColorNames.ContainsKey(o.CursorColor)?" · "+L(cursorColorNames[o.CursorColor]):""),
                applyProfile||acceptedSteps.Contains("CursorPage")||cursorChanged,x=>{x.Cursor=o.Cursor;x.CursorColor=o.CursorColor;x.CursorSize=o.CursorSize;x.CursorTextures=o.CursorTextures;});
            // Completing the wizard includes saved icon settings. Jumping straight to
            // Icons and changing one timer still leaves unrelated settings alone.
            bool includeSaved=applyProfile||b==null||acceptedSteps.Contains("CursorPage");
            foreach(var key in o.Timers.Keys){
                string id=key;int n=o.Timers[id];
                if(n!=a.Timers[id])add("IconsPage",L(id=="reload_timer"?"КД при прицеливании":"Время строительства"),ScaleLabel(a.Timers[id])+"  →  "+ScaleLabel(n),includeSaved||b.Timers[id]!=n,x=>x.Timers[id]=n);
            }
            foreach(var key in Engine.IconIds){
                string id=key;int alpha=o.Icons[id],size=o.IconSizes[id];
                if(alpha!=a.Icons[id]||size!=a.IconSizes[id])add("IconsPage",L(iconNames[id]),L("Непрозрачность")+" "+alpha+"%\n"+L("Размер")+" "+size+"%",includeSaved||b.Icons[id]!=alpha||b.IconSizes[id]!=size,x=>{x.Icons[id]=alpha;x.IconSizes[id]=size;});
            }
            if(o.SkipIntro!=a.SkipIntro)add("IconsPage",L("Пропускать заставку"),Flag(o.SkipIntro==true),includeSaved||b.SkipIntro!=o.SkipIntro,x=>x.SkipIntro=o.SkipIntro);
            // The final page is optional. A direct timer edit must not reapply a
            // previously saved background. A full pass or loaded profile includes it.
            bool includeArt=applyProfile||b==null||acceptedSteps.Contains("HudPage");
            bool direct=CanInstall&&acceptedSteps.Count==0&&!list.Any(c=>c.Enabled);
            if(o.RestoreBackground)add("BackgroundPage",L("Фоны"),L("Вернуть"),true,x=>x.RestoreBackground=true);
            if(o.MenuBackground!=null)add("BackgroundPage",L("Главное меню"),o.BackgroundLogo?T("Новый фон с логотипом","New image with logo"):L("новый фон"),
                includeArt||o.MenuBackground!=b.MenuBackground||o.BackgroundLogo!=b.BackgroundLogo||(direct&&!a.MenuBackground),
                x=>{x.MenuBackground=o.MenuBackground;x.BackgroundLogo=o.BackgroundLogo;});
            if(o.ScreensBackground!=null)add("BackgroundPage",L("Лобби и другие экраны"),L("новый фон"),
                includeArt||o.ScreensBackground!=b.ScreensBackground||(direct&&!a.ScreensBackground),x=>x.ScreensBackground=o.ScreensBackground);
            return list;
        }
        internal static Options Plan(IEnumerable<Change> changes){
            var result=new Options();foreach(var c in changes.Where(i=>i.Enabled))c.Apply(result);
            if(result.Crosshair!=null)result.KeepCrosshair=false;
            if(result.Cursor!=null)result.KeepCursorArt=false;
            return result;
        }
        internal async Task Review(bool restore,bool showSheet=true){
            if(busy||!statusReady||SheetView.OpenSheets(Window).Any()||(restore?Page!="BackupPage"||!Installed.HasBackup:!CanInstall))return;
            var changes=restore?new List<Change>():Pending(Selection());
            if(!restore&&changes.Count==0)return;
            if(restore||showSheet){
                var sheet=new ReviewSheet(Window,lang=="en",changes,restore);
                if(sheet.ShowDialog()!=true){if(sheet.EditPage!=null)GoTo(sheet.EditPage);return;}
            }
            if(!restore&&!changes.Any(c=>c.Enabled))return;
            await RunInstall(restore,Plan(changes),restore?L("Вернуть оригинал"):String.Join(", ",changes.Where(c=>c.Enabled).Select(c=>c.Name+" · "+c.Detail.Replace("\n"," "))));
        }
        internal string SkinHint(Options o){
            if(!o.Hud)return "";
            string wanted=Engine.RequiresDefaultHudSkin(o.Layout)?"base":o.Skin;
            var items=new List<string>();
            if(Engine.GameSkin(game,false)!=wanted)items.Add(T("Скин HUD","HUD Skin")+" — "+L(skinNames[wanted]));
            if(o.Layout=="zors"&&Engine.GameSkin(game,true)!="base")items.Add(T("Скин меню","Menu Skin")+" — "+L(skinNames["base"]));
            return items.Count==0?"":"\n\n"+T("Проверь в Forts → Настройки → Игра","Check Forts → Settings → Game")+"\n"+String.Join("\n",items);
        }
        void LaunchGame(){
            if(busy||!Engine.IsGame(game))return;
            try{Process.Start(new ProcessStartInfo(Path.Combine(game,"Forts.exe")){WorkingDirectory=game,UseShellExecute=true});Window.Close();}
            catch(Exception e){Text("WorkText",e.Message);}
        }
        string GameReport(){
            string log=Engine.Settings(game,"log.txt"),version=null;
            try{if(log!=null){var m=Regex.Match(String.Join("\n",File.ReadLines(log).Take(500)),@"Forts Version:\s*([\d.]+ r\d+)");if(m.Success)version=m.Groups[1].Value;}}catch(IOException){}
            return (version==null?T("Версия неизвестна","Unknown version"):"Forts "+version+T(" · последний запуск"," · last run"))+"    /    "+(Installed.HudCompatible?T("HUD совместим","HUD compatible"):T("Проверь файлы HUD","Check HUD files"));
        }
    }
}
