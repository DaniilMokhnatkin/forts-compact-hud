using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;

namespace FortsSetup {
    public sealed class HudSkinWarningDialog : SheetView {
        public readonly Button Acknowledge;
        public static string Message(bool en,bool defaultSkin=true,string selectedSkin=null,bool menuDefault=false) {
            if(menuDefault)return en?
                "For Zors.o, set both options to Default in Forts:\n\n• Settings → Game → HUD Skin → Default\n• Settings → Game → Menu Skin (background) → Default\n\nOther skins can display the HUD or menu background incorrectly. Restart Forts after changing these settings.":
                "Для Zors.o включи обе настройки «По умолчанию» в Forts:\n\n• Настройки → Игра → Скин HUD → По умолчанию\n• Настройки → Игра → Скин меню (фон) → По умолчанию\n\nС другими скинами HUD или фон меню могут отображаться неправильно. После изменения настроек перезапусти Forts.";
            if(!defaultSkin)return en?
                "For Starkoff, the HUD skin selected in this installer must match the one used in Forts.\n\nSelected in this installer: "+selectedSkin+". Check Settings → Game → HUD Skin in Forts. If the game uses another skin, select that same skin in the installer and reinstall the HUD.":
                "Для Starkoff скин HUD в сетапе должен совпадать с выбранным в Forts.\n\nСейчас в сетапе: «"+selectedSkin+"». Проверь в Forts: Настройки → Игра → Скин HUD. Если в игре выбран другой скин, выбери такой же в сетапе и переустанови HUD.";
            return en?"In Forts, open Settings → Game → HUD Skin and select Default.\n\nOther skins can display this HUD's panels, buttons and icons incorrectly. Restart Forts after changing the skin.":
                "В Forts открой Настройки → Игра → Скин HUD и выбери «По умолчанию».\n\nС другими скинами панели, кнопки и значки этого HUD могут отображаться неправильно. После смены скина перезапусти Forts.";
        }
        public HudSkinWarningDialog(Window owner,bool en,bool defaultSkin=true,string selectedSkin=null,bool menuDefault=false):base(owner) {
            Width=560;
            string title=defaultSkin?(en?"Select the Default HUD skin":"Включи HUD «По умолчанию»"):(en?"Match the HUD skins":"Скины HUD должны совпадать");
            if(menuDefault)title=en?"Zors.o: Default HUD and menu":"Zors.o: HUD и меню «По умолчанию»";
            var body=Layout(title,en?"Installation complete · required game setting":"Установка завершена · обязательная настройка в игре",en?"Close":"Закрыть");
            body.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            body.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var text=new TextBlock{Text=Message(en,defaultSkin,selectedSkin,menuDefault),TextWrapping=TextWrapping.Wrap,Foreground=Sheet.Colour("#F0DDB8"),FontSize=13,LineHeight=20};
            AutomationProperties.SetName(text,Message(en,defaultSkin,selectedSkin,menuDefault));
            var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(30)});row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(new System.Windows.Shapes.Path{Data=(Geometry)owner.FindResource("IconWarning"),Stroke=Sheet.Colour("#FFB340"),StrokeThickness=1.5,StrokeLineJoin=PenLineJoin.Round,Width=17,Height=17,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,1,0,0)});
            Grid.SetColumn(text,1);row.Children.Add(text);
            body.Children.Add(new Squircle{Radius=10,Background=Sheet.Colour("#1FFF9F0A"),Padding=new Thickness(16,14,16,14),Margin=new Thickness(0,0,0,16),Child=row});
            Acknowledge=new Button{Content=en?"Understood":"Понятно",Style=Sheet.Style(owner,"Primary"),IsDefault=true,HorizontalAlignment=HorizontalAlignment.Right};
            AutomationProperties.SetAutomationId(Acknowledge,"AcknowledgeHudSkinWarning");Grid.SetRow(Acknowledge,1);body.Children.Add(Acknowledge);Acknowledge.Click+=(s,e)=>DialogResult=true;
        }
    }
}
