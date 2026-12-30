using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using static Art;

// Display-only learner transcriptions. Keep synthesis input and scoring phonemes independent.
static class LearnerIpa {
    static readonly Dictionary<string,(string us,string uk)> Forms=new Dictionary<string,(string,string)>(StringComparer.OrdinalIgnoreCase){
        {"Sunday",("ˈsʌn.deɪ","ˈsʌn.deɪ")},
        {"Monday",("ˈmʌn.deɪ","ˈmʌn.deɪ")},
        {"Tuesday",("ˈtuːz.deɪ","ˈtjuːz.deɪ")},
        {"Wednesday",("ˈwenz.deɪ","ˈwenz.deɪ")},
        {"Thursday",("ˈθɝːz.deɪ","ˈθɜːz.deɪ")},
        {"Friday",("ˈfraɪ.deɪ","ˈfraɪ.deɪ")},
        {"Saturday",("ˈsæt̬.ɚ.deɪ","ˈsæt.ə.deɪ")},
        {"computer",("kəmˈpjuː.t̬ɚ","kəmˈpjuː.tə")},
        {"apple",("ˈæp.əl","ˈæp.əl")},
        {"about",("əˈbaʊt","əˈbaʊt")}
    };
    internal static string Lookup(string text,VoiceConfig cfg){
        string word=(text??"").Trim().TrimEnd('.','!','?',',','。','！','？');
        if(!Forms.TryGetValue(word,out var f))return null;
        return "/"+(cfg?.Voice=="bf_emma"?f.uk:f.us)+"/";
    }
    internal static string Filter(string text,string value){
        var ipa=(value??"").Trim();
        var bare=ipa.Trim('/','[',']',' ');
        // Some valid short transcriptions match their spelling (e.g. /pen/).
        if(bare.Equals((text??"").Trim(),StringComparison.OrdinalIgnoreCase)&&
            Regex.IsMatch(bare,@"[acoqxy]|[aeiou]{2}|[aeiou].+[aeiou]",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return "";
        return ipa;
    }
    internal static string Display(StudyCard card,VoiceConfig cfg){
        if(card.IpaReviewed)return card.IPA;
        return Lookup(card.Question,cfg)??Filter(card.Question,card.IPA);
    }
    internal static void Apply(SpeechEngine.Result result,string text,VoiceConfig cfg){
        result.ipa=Lookup(text,cfg)??result.ipa;
        if(result.words==null)return;
        foreach(var w in result.words)w.ipa=Lookup(w.word,cfg)??w.ipa;
    }
}
partial class Study {
    void CheckWordIpa(StudyCard card){
        bool changed=false;
        Modal(Lang.Get("核对音标"),s=>{
            var edit=Field(LearnerIpa.Display(card,data.Voice),160);
            edit.FontFamily=new System.Windows.Media.FontFamily("Segoe UI, Lucida Sans Unicode");
            var reference=LearnerIpa.Lookup(card.Question,data.Voice);
            var find=ActionBtn(Lang.Get("本地标注"),()=>s.Run(async ct=>{
                string value=reference??(await SpeechEngine.Local(data.Voice,card.Question,null,ct,guide:true)).ipa;
                ct.ThrowIfCancellationRequested();
                edit.Text=value;
            }),false);
            var save=ActionBtn(Lang.Get("保存音标"),()=>{
                string value=edit.Text.Trim();
                if(string.IsNullOrEmpty(LearnerIpa.Filter(card.Question,value))){
                    s.Note.Text=Lang.Get("请填写音标，或点「本地标注」。");return;
                }
                card.IPA=value;card.IpaReviewed=true;Save();changed=true;s.Close();
            });
            s.Add(Latin(card.Question,23,ink,true),T(Lang.Get("原有音标")+"  "+(string.IsNullOrWhiteSpace(card.IPA)?"—":card.IPA),14,muted),
                T(Lang.Get(data.Voice.VoiceName()),14,blue),edit,T(Lang.Get("不同语境可能有不同读音。可手动修改，保存后才会更新这张卡片。"),13,muted),
                Wrap(find,VoiceButton(Lang.Get("听示范"),18,()=>s.Run(ct=>SpeakForStudy(card.Question,ct))),save));
        },475,580);
        StopSound();if(changed)Draw();
    }
}
