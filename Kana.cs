using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;

static class Kana {
    static readonly Dictionary<string,string> Spell=new Dictionary<string,string>();
    static readonly Dictionary<string,string> Latin=new Dictionary<string,string>();
    static Kana(){
        void Add(string latin,string kana){
            Spell[latin]=kana;if(!Latin.ContainsKey(kana))Latin[kana]=latin;
        }
        foreach(var row in new[]{"a i u e o あいうえお","ka ki ku ke ko かきくけこ","sa shi su se so さしすせそ",
            "ta chi tsu te to たちつてと","na ni nu ne no なにぬねの","ha hi fu he ho はひふへほ",
            "ma mi mu me mo まみむめも","ya yu yo やゆよ","ra ri ru re ro らりるれろ","wa wo nn わをん",
            "ga gi gu ge go がぎぐげご","za ji zu ze zo ざじずぜぞ","da di du de do だぢづでど",
            "ba bi bu be bo ばびぶべぼ","pa pi pu pe po ぱぴぷぺぽ","xa xi xu xe xo ぁぃぅぇぉ","xya xyu xyo xtsu ゃゅょっ",
            "si ti tu hu zi xtu ltu ltsu vu - しちつふじっっっゔー"}){
            var a=row.Split(' ');for(int i=0;i<a.Length-1;i++)Add(a[i],a.Last()[i].ToString());
        }
        foreach(var pair in "kyき shし chち nyに hyひ myみ ryり gyぎ jじ byび pyぴ syし tyち zyじ jyじ dyぢ cyち".Split(' '))
            for(int i=0;i<3;i++)Add(pair.Substring(0,pair.Length-1)+"auo"[i],pair.Last().ToString()+"ゃゅょ"[i]);
        foreach(var pair in "faふぁ fiふぃ feふぇ foふぉ thiてぃ dhiでぃ sheしぇ jeじぇ cheちぇ wiうぃ weうぇ".Split(' '))
            Add(pair.Substring(0,pair.Length-2),pair.Substring(pair.Length-2));
    }
    internal static string Hira(string text)=>new string((text??"").Trim().Normalize(NormalizationForm.FormKC)
        .Select(c=>c>='ァ'&&c<='ヶ'?(char)(c-96):c).ToArray());
    internal static string Convert(string text,bool complete){
        var s=Hira(text).ToLowerInvariant();var output=new StringBuilder();
        for(int i=0;i<s.Length;){
            char c=s[i],next=i+1<s.Length?s[i+1]:'\0';
            if(c=='n'&&(next=='\''||next=='\0'&&complete||next>='a'&&next<='z'&&!"aiueoy".Contains(next))){
                output.Append('ん');i++;
                if(next=='\''||next=='n'&&(i+1==s.Length||!"aiueoy".Contains(s[i+1])))i++;
                continue;
            }
            if((c==next&&"bcdfghjklmpqrstvwxyz".Contains(c))||(c=='t'&&next=='c')){output.Append('っ');i++;continue;}
            int n=Math.Min(4,s.Length-i);
            while(n>0&&!Spell.ContainsKey(s.Substring(i,n)))n--;
            if(n==0)output.Append(s[i++]);else{output.Append(Spell[s.Substring(i,n)]);i+=n;}
        }
        return output.ToString();
    }
    internal static string Roman(string text){
        string s=Hira(text),result="";bool doubleNext=false;
        for(int i=0;i<s.Length;i++){
            string key=s[i].ToString();
            if(key=="っ"&&i+1<s.Length){doubleNext=true;continue;}
            if(i+1<s.Length&&Latin.ContainsKey(s.Substring(i,2))){key=s.Substring(i,2);i++;}
            string part=Latin.TryGetValue(key,out var r)?r:key;
            if(key=="ん")part=i+1<s.Length&&"あいうえおやゆよ".Contains(s[i+1])?"n'":"n";
            result+=(doubleNext?part.Substring(0,1):"")+part;doubleNext=false;
        }
        return result;
    }
}
static class WordSeeds {
    static readonly WordBook English=new WordBook{Name="日常英语"};
    static readonly WordBook Exam=new WordBook{Name="雅思常用词"};
    static readonly WordBook Japan=new WordBook{Name="日语入门"};
    static readonly WordBook Goju=new WordBook{Name="五十音"};
    static readonly WordBook More=new WordBook{Name="日语进阶"};
    static WordSeeds(){
        void Fill(WordBook b,string rows,bool ja){
            foreach(var line in rows.Trim().Split('\n')){
                var a=line.Trim().Split('|');
                b.Items.Add(new Lexeme{Text=a[0],Reading=ja?a[1]:"",Ipa=ja?"":a[1],Meaning=a[2],Sample=a[3],Form=a.Length>4?a[4]:""});
            }
        }
        Fill(English,@"
Sunday|/ˈsʌn.deɪ/|星期日|The library closes early on Sunday.
Monday|/ˈmʌn.deɪ/|星期一|Our new class starts on Monday.
Tuesday|/ˈtuːz.deɪ/|星期二|Can we meet on Tuesday?
Wednesday|/ˈwenz.deɪ/|星期三|We play tennis every Wednesday.
Thursday|/ˈθɝːz.deɪ/|星期四|Thursday is my busiest day.
Friday|/ˈfraɪ.deɪ/|星期五|The results come out on Friday.
Saturday|/ˈsæt̬.ɚ.deɪ/|星期六|I work on Saturday mornings.
morning|/ˈmɔːrnɪŋ/|早晨|I walk to school every morning.
library|/ˈlaɪbreri/|图书馆|The library opens at nine.
ticket|/ˈtɪkɪt/|票|Keep your ticket until you leave.
station|/ˈsteɪʃən/|车站|Meet me outside the station.
address|/ˈædres/|地址|Write your address here.
answer|/ˈænsər/|回答|Can you explain your answer?
question|/ˈkwestʃən/|问题|I have a question about the map.
friend|/frend/|朋友|My friend lives nearby.
breakfast|/ˈbrekfəst/|早餐|Would you like some breakfast?
weather|/ˈweðər/|天气|The weather changed quickly.
water|/ˈwɔːtər/|水|Please bring some water.
school|/skuːl/|学校|Our school has a pool.
book|/bʊk/|书|This book belongs to May.
apple|/ˈæp.əl/|苹果|Cut the apple in half.
computer|/kəmˈpjuː.t̬ɚ/|电脑|My computer is running slowly.
tomorrow|/təˈmɑːroʊ/|明天|See you tomorrow.
yesterday|/ˈjestərdeɪ/|昨天|It rained yesterday.
look after||照顾|Could you look after my cat?
arrive|/əˈraɪv/|到达|What time will you arrive?
begin|/bɪˈɡɪn/|开始|Let us begin with a story.
together|/təˈɡeðər/|一起|We study together.
practice|/ˈpræktɪs/|练习|I need more practice.
remember|/rɪˈmembər/|记得|Do you remember this place?",false);
        Fill(Exam,@"
available|/əˈveɪləbəl/|可用的，有空的|Are any rooms available tonight?
appointment|/əˈpɔɪntmənt/|预约|Please confirm your appointment.
convenient|/kənˈviːniənt/|方便的|Is noon convenient for you?
cancel|/ˈkænsəl/|取消|We may have to cancel the trip.
accommodation|/əˌkɑːməˈdeɪʃən/|住宿|The fee includes accommodation.
schedule|/ˈskedʒuːl/|日程表|Check the schedule before booking.
reservation|/ˌrezərˈveɪʃən/|预订|The hotel found our reservation.
registration||登记，注册|Registration ends at noon.
entrance||入口|The main entrance is closed.
departure||出发，离开|The departure time has changed.
facility||设施|The facility is open to students.
equipment||设备|All safety equipment is provided.
opportunity||机会|This is a rare opportunity.
environment||环境|Cleaner transport helps the environment.
evidence||证据|There is little evidence for this claim.
research||研究|The research took two years.
significant||显著的|The results show a significant change.
increase||增加|Prices may increase next year.
decrease||减少|Waste will decrease over time.
compare||比较|Compare the two charts.
contrast||对比，差异|The contrast is striking.
average||平均的|The average cost fell.
approximately||大约|It takes approximately an hour.
population||人口|The population has doubled.
sustainable||可持续的|The city needs sustainable transport.
reliable||可靠的|We need a reliable source.
requirement||要求|Experience is a requirement.
benefit||益处|What is the main benefit?
necessary||必要的|No equipment is necessary.
recommend||推荐|Which course would you recommend?",false);
        Fill(Japan,@"
学校|がっこう|学校|学校へ行きます。
学生|がくせい|学生|私は学生です。
先生|せんせい|老师|先生に聞きます。
日本語|にほんご|日语|日本語を勉強します。
今日|きょう|今天|今日は暑いです。
明日|あした|明天|明日また会いましょう。
昨日|きのう|昨天|昨日は雨でした。
日曜日|にちようび|星期日|日曜日は休みです。
朝|あさ|早晨|朝はパンを食べます。
水|みず|水|水をください。
本|ほん|书|本を読みます。
電車|でんしゃ|电车|電車で行きます。
駅|えき|车站|駅で待ちます。
友達|ともだち|朋友|友達と遊びます。
図書館|としょかん|图书馆|図書館で勉強します。
おばさん|おばさん|阿姨|おばさんに会いました。
おばあさん|おばあさん|奶奶，老奶奶|おばあさんは元気です。
切手|きって|邮票|切手を買います。
猫|ねこ|猫|猫がいます。
コーヒー|こーひー|咖啡|コーヒーを飲みます。
食べる|たべる|吃|ご飯を食べます。|たべて
書く|かく|写|手紙を書きます。|かいて
読む|よむ|读|新聞を読みます。|よんで
行く|いく|去|駅へ行きます。|いって
見る|みる|看|映画を見ます。|みて
飲む|のむ|喝|お茶を飲みます。|のんで
話す|はなす|说话|日本語で話します。|はなして
買う|かう|买|本を買います。|かって
来る|くる|来|明日来ます。|きて
する|する|做|毎日運動します。|して",true);
        Fill(More,@"
予約|よやく|预约|部屋を予約しました。
都合|つごう|方便，情况|明日は都合がいいです。
経験|けいけん|经验|経験が必要です。
理由|りゆう|理由|理由を教えてください。
約束|やくそく|约定|約束を守ります。
注意|ちゅうい|注意|足元に注意してください。
準備|じゅんび|准备|旅行の準備をします。
必要|ひつよう|必要|切符が必要です。
練習|れんしゅう|练习|会話の練習をします。
質問|しつもん|提问|質問があります。
生活|せいかつ|生活|生活が変わりました。
生まれる|うまれる|出生|東京で生まれました。|うまれて
生きる|いきる|生活，生存|今を生きる。|いきて
覚える|おぼえる|记住|名前を覚えます。|おぼえて
忘れる|わすれる|忘记|鍵を忘れました。|わすれて
泳ぐ|およぐ|游泳|海で泳ぎます。|およいで
待つ|まつ|等候|ここで待ちます。|まって
遊ぶ|あそぶ|玩耍|公園で遊びます。|あそんで
帰る|かえる|回去|家に帰ります。|かえって
勉強する|べんきょうする|学习|毎日勉強します。|べんきょうして
高い|たかい|高的，贵的|値段が高いです。|たかくて
安い|やすい|便宜的|この店は安いです。|やすくて
良い|いい|好的|天気がいいです。|よくて
楽しい|たのしい|开心的|旅行は楽しいです。|たのしくて",true);
        foreach(char c in "あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをん"){
            var k=c.ToString();
            Goju.Items.Add(new Lexeme{Text=((char)(c+96)).ToString(),Reading=k,Meaning=Kana.Roman(k),Sample=k+"　↔　"+(char)(c+96)});
        }
    }
    internal static WordBook[] For(bool ja)=>ja?new[]{Japan,Goju,More}:new[]{English,Exam};
}
