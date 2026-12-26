using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace FortsSetup {
    // Forts 1.40 uses a text parent for aiming and an image parent for cost previews.
    // Patch just the layout fields in their existing Lua tables. Keep names and
    // children intact because the game updates these controls while playing.
    internal static class TimerScreens {
        const string Screens=@"data\ui\screens\";
        public static readonly Dictionary<string,string[]> Files=new Dictionary<string,string[]> {
            {"reload_timer",new[]{Screens+"mouse_states.lua"}},
            {"build_timer",new[]{Screens+"cost-preview.lua",Screens+"context_cost_preview.lua",Screens+"context_time_preview.lua"}}
        };
        public static bool Valid(int value){return value==0||value>=50&&value<=150&&value%5==0;}
        static readonly Regex Element=new Regex(
            @"\bName\s*=\s*""(?<name>reload_timer|reload_timer_icon|Time|TimeCost)""\s*,"+
            @"(?<head>[^{}]*?)\bControl\s*=\s*\{\s*"+
            @"Position\s*=\s*\{\s*(?<x>-?[\d.]+)\s*,\s*(?<y>-?[\d.]+)\s*,?\s*\}\s*,"+
            @"(?<scripts>[^{}]*?)\bSize\s*=\s*\{\s*(?<w>[\d.]+)\s*,\s*(?<h>[\d.]+)\s*,?\s*\}");
        static readonly Regex FontSize=new Regex(@"\bSize\s*=\s*(?<size>[\d.]+)");
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        static string Number(double n){return n.ToString("0.###",Inv);}
        static IOException Unsupported(){return new IOException("Формат таймера не поддерживается. Верни стандартный размер или проверь файлы Forts.");}

        public static byte[] Apply(byte[] original,string key,int percent){
            var encoding=new UTF8Encoding(false,true);
            string text=encoding.GetString(original);
            bool reload=key=="reload_timer";
            string parent=reload?"reload_timer":"Time",child=reload?"reload_timer_icon":"TimeCost";
            double scale=percent/100.0;
            int pairs=0;
            bool needChild=false;
            string result=Element.Replace(text,m=>{
                string name=m.Groups["name"].Value;
                if(name!=(needChild?child:parent))throw Unsupported();
                bool nested=needChild;
                needChild=!needChild;
                if(nested)pairs++;
                string head=m.Groups["head"].Value,scripts=m.Groups["scripts"].Value;
                if(Regex.IsMatch(scripts,@"\bVisible\s*="))throw Unsupported();
                string prefix="Name = \""+name+"\","+head;
                if(percent==0){
                    // The engine may set Visible again when the countdown starts.
                    // Keep the entire group outside the viewport even in that case.
                    if(nested)return m.Value;
                    scripts=Regex.Replace(scripts,@"ScriptX\s*=\s*""[^""]*""\s*,","");
                    return prefix+"Control = { Visible = false, Position = { -30000, 0, }, "+scripts+"Size = { 0, 0, }";
                }
                Func<string,double> read=id=>Double.Parse(m.Groups[id].Value,Inv);
                if(name=="reload_timer"||name=="TimeCost"){
                    // StateMetal inherits its font size from the Normal style.
                    var font=FontSize.Match(head);
                    if(font.Success)prefix=FontSize.Replace(prefix,"Size = "+Number(Double.Parse(font.Groups["size"].Value,Inv)*scale));
                    else prefix+="Size = "+Number(read("h")*scale)+", ";
                }
                double positionScale=nested?scale:1;
                if(nested)scripts=Regex.Replace(scripts,@"(Parent[TLR]\s*[+-]\s*)([\d.]+)",
                    a=>a.Groups[1].Value+Number(Double.Parse(a.Groups[2].Value,Inv)*scale));
                return prefix+"Control = { Position = { "+Number(read("x")*positionScale)+", "+Number(read("y")*positionScale)+", },"+
                    scripts+"Size = { "+Number(read("w")*scale)+", "+Number(read("h")*scale)+", }";
            });
            if(pairs==0||needChild||Regex.Matches(text,@"\bName\s*=\s*"""+parent+@"""").Count!=pairs)throw Unsupported();
            return encoding.GetBytes(result);
        }
    }
}
