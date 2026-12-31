using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using static Lang;

public partial class Data {
    public string ExamPolicy="均衡组卷";
    public List<StudyResource> Resources=new List<StudyResource>();
}
public sealed class StudyResource {
    public string Id="",Name="",Source="",Url="",Subject="",Stamp="",Digest="";
    public int Grade;
    public string ETag="",EditionUrl="";
    public bool Ja;
    public WordBook Vocabulary;
    public List<QuizItem> Questions=new List<QuizItem>();
    internal int Count=>Vocabulary?.Items.Count??Questions.Count;
    internal bool Applies(int grade,string subject)=>Vocabulary==null&&
        (Grade==grade||Grade==12&&grade>=10&&grade<=12)&&Subject==subject;
}
sealed class ResourceSpec {
    internal string Id,Name,Source,Url,Subject,Kind;
    internal int Grade;
    internal bool Words=>Kind=="en"||Kind=="ja"||Kind=="ielts";
    internal const string Raw="https://raw.githubusercontent.com/";
    internal static IEnumerable<ResourceSpec> All(){
        int i=0;
        foreach(string name in new[]{"初中","高中","四级","六级","考研","托福","SAT"}){
            ++i;
            yield return new ResourceSpec{Id="en"+i,Kind="en",Name=name+"英语",Source="KyleBing / english-vocabulary",
                Url=Raw+"KyleBing/english-vocabulary/master/"+i+"%20"+Uri.EscapeDataString(name+"-乱序.txt")};
        }
        yield return new ResourceSpec{Id="ielts",Kind="ielts",Name="雅思 IELTS",Source="KyleBing / english-vocabulary",
            Url=Raw+"KyleBing/english-vocabulary/master/full_line_jsonl/simple/"+Uri.EscapeDataString("乱序/雅思.jsonl").Replace("%2F","/")};
        for(int n=5;n>=1;--n)yield return new ResourceSpec{Id="ja"+n,Kind="ja",Name="JLPT N"+n,Source="lslab / jlpt-word-list · EN",
            Url=Raw+"lslab/jlpt-word-list/master/src/n"+n+".csv"};
        foreach(var pair in new[]{"数学|Math_I","数学|Math_II","语文|Chinese_Lang_and_Usage","物理|Physics","化学|Chemistry","生物|Biology","地理|Geography","思想政治|Political_Science","历史|History"}){
            var a=pair.Split('|');
            yield return new ResourceSpec{Id="gk"+a[1],Name="高考 · "+a[0]+(a[1].StartsWith("Math")?a[1].Substring(5):""),Grade=12,Subject=a[0],Kind="gk",Source="GAOKAO-Bench · 2010–2022",
                Url=Raw+"OpenLMLab/GAOKAO-Bench/main/Data/Objective_Questions/2010-2022_"+a[1]+"_MCQs.json"};
        }
        foreach(var pair in new[]{"03-言语理解与表达|言语理解","04-数量关系|数量关系","05-判断推理|判断推理","02-常识判断|常识判断","01-政治理论|政治理论"}){
            var a=pair.Split('|');
            yield return new ResourceSpec{Id="xc"+a[0].Substring(0,2),Name="国考 · "+a[1],Grade=18,Subject=a[1],Kind="gov",Source="ERRRC · 副省级 · 网友回忆版",
                Url=Raw+"ERRRC/xingcezhenti/main/"+Uri.EscapeDataString(a[0])+"/"+Uri.EscapeDataString("2026年国家公务员录用考试《行测》题（副省级网友回忆版）.md")};
        }
        yield return new ResourceSpec{Id="college",Name="大学数学综合",Grade=Learning.HigherMath,Subject="综合练习",Kind="cm",Source="CMMLU · 综合评测",
            Url=Raw+"haonan-li/CMMLU/master/data/test/college_mathematics.csv"};
        yield return new ResourceSpec{Id="civil",Name="公务员综合",Grade=18,Subject="综合练习",Kind="cm",Source="CMMLU · 综合评测",
            Url=Raw+"haonan-li/CMMLU/master/data/test/chinese_civil_service_exam.csv"};
    }
    internal static JavaScriptSerializer Json()=>new JavaScriptSerializer{MaxJsonLength=16000000,RecursionLimit=36};
    internal static string Hash(string input){
        using(var sha=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(input))).Replace("-","");
    }
    internal static bool Compatible(StudyResource old,StudyResource next){
        if(next.Id!=old.Id||next.Url!=old.Url||old.Subject!=next.Subject||old.Grade!=next.Grade||
            next.Count==0||next.Count*5<old.Count*4)return false;
        if(old.Vocabulary!=null){
            if(next.Vocabulary==null||old.Ja!=next.Ja)return false;
            var existing=new HashSet<string>(old.Vocabulary.Items.Select(w=>w.Key));
            return next.Vocabulary.Items.Count(w=>existing.Contains(w.Key))*5>=old.Count*4;
        }
        if(old.EditionUrl!=""&&string.CompareOrdinal(old.EditionUrl,next.EditionUrl)>0)return false;
        return next.Vocabulary==null&&next.Questions.All(Bank.Valid);
    }
    internal static int LatestEdition(string index,int maxYear){
        var years=Regex.Matches(index,@"(?m)^\|\s*(20\d\d)\s*\|\s*国考\s*\|.*?\1年国家公务员录用考试《行测》题（副省级网友回忆版）")
            .Cast<Match>().Select(m=>int.Parse(m.Groups[1].Value)).Where(y=>y>=2026&&y<=maxYear);
        return years.DefaultIfEmpty(2026).Max();
    }
    internal async Task<StudyResource> Fetch(CancellationToken ct,string tag=""){
        using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(38),MaxResponseContentBufferSize=12000000}){
            client.DefaultRequestHeaders.UserAgent.ParseAdd("deepseek-study/1.2");
            string edition=Url;
            int year=2026;
            if(Kind=="gov"){
                try{
                    var index=Url.Substring(0,Url.LastIndexOf('/')+1)+"README.md";
                    using(var listing=await client.GetAsync(index,ct)){
                        if(listing.IsSuccessStatusCode)year=LatestEdition(await listing.Content.ReadAsStringAsync(),Learning.BeijingNow().Year+1);
                    }
                    edition=Url.Replace("2026",year.ToString());
                }catch(Exception){ct.ThrowIfCancellationRequested();}
            }
            if(!string.IsNullOrEmpty(tag)&&System.Net.Http.Headers.EntityTagHeaderValue.TryParse(tag,out var etag))client.DefaultRequestHeaders.IfNoneMatch.Add(etag);
            using(var response=await client.GetAsync(edition,ct)){
                if(response.StatusCode==System.Net.HttpStatusCode.NotModified)return null;
                if(!response.IsSuccessStatusCode)throw new InvalidDataException(Get("下载失败，已保留原有资源。")+" HTTP "+(int)response.StatusCode);
                var raw=new UTF8Encoding(false,true).GetString(await response.Content.ReadAsByteArrayAsync()).TrimStart('\ufeff');
                var result=await Task.Run(()=>Parse(raw),ct);
                result.ETag=response.Headers.ETag?.ToString()??"";
                result.EditionUrl=edition;
                if(year>2026){
                    result.Source=result.Source.Replace("2026",year.ToString());
                    foreach(var q in result.Questions)q.Origin=q.Origin.Replace("2026",year.ToString());
                }
                return result;
            }
        }
    }
    sealed class Definition {public string translation{get;set;}}
    sealed class WordRow {public string word{get;set;}public Definition[] translations{get;set;}}
    sealed class ExamRow {public string year{get;set;}public string category{get;set;}public string question{get;set;}public string[] answer{get;set;}public string analysis{get;set;}}
    sealed class Collection {public ExamRow[] example{get;set;}}
    internal StudyResource Parse(string raw){
        var r=new StudyResource{Id=Id,Name=Name,Source=Source,Subject=Subject,Grade=Grade,Url=Url,Stamp=Store.Now(),Digest=Hash(raw),Ja=Kind=="ja"};
        if(Kind=="gov")r.Source=Source+" · 2026";
        var json=Json();
        if(Words){
            if(Kind=="ielts"){
                var lines=new StringBuilder();
                foreach(var line in raw.Split('\n').Where(x=>x.Trim()!="")){
                    var item=json.Deserialize<WordRow>(line);
                    if(item?.translations!=null)lines.AppendLine(item.word+"\t"+string.Join("；",item.translations.Select(a=>a.translation)));
                }
                raw=lines.ToString();
            }
            if(r.Ja)raw=string.Join("\n",raw.Replace("\r","").Split('\n').Skip(1).Select(s=>WordImport.Columns(s)).Where(x=>x.Length>=3).Select(x=>string.Join("\t",x.Take(3))));
            var lex=new WordBook{Name=Name};
            // Parse in chunks so large, deduplicated provider lists do not hit the manual import limit.
            var keys=new HashSet<string>();
            var rows=raw.Split('\n');
            for(int offset=0;offset<rows.Length;offset+=8000){
                string chunk=string.Join("\n",rows.Skip(offset).Take(8000));
                foreach(var w in WordImport.Parse(chunk,r.Ja).Items){
                    if(keys.Add(w.Key))lex.Items.Add(w);
                }
            }
            if(lex.Items.Count<80||lex.Items.Count>20000)throw new InvalidDataException(Get("未找到可用的词条或试题。"));
            r.Vocabulary=lex;
        }else{
            var seen=new HashSet<string>();
            void Add(string text,string[] options,string answer,string why,string topic,string origin){
                text=(text??"").Trim();
                if(text==""||Regex.IsMatch(text+" "+string.Join(" ",options),@"(?i)<img|!\[|如图|下图|见图|如表|下表|上图|上表|上述材料|根据材料|根据上述|图示|includegraphics|\\begin\{figure\}"))return;
                var item=new QuizItem{subject=Subject,topic=topic,q=text,answer=answer,why=string.IsNullOrWhiteSpace(why)?Get("参考题库答案"):ReviewThread.Clip(why,880),
                    options=options,Origin=origin};
                item.Prepare();
                if(Bank.Valid(item)&&seen.Add(Bank.Key(item)))r.Questions.Add(item);
            }
            if(Kind=="cm"){
                foreach(var line in raw.Split('\n').Skip(1)){
                    var c=WordImport.Columns(line.Trim());
                    if(c.Length==7)Add(c[1],c.Skip(2).Take(4).ToArray(),c[6],"",Name,Source+" · #"+c[0]);
                }
            }else if(Kind=="gk"){
                int no=0;
                foreach(var row in json.Deserialize<Collection>(raw).example){
                    no++;

                    if(row.answer==null||row.question==null||row.answer.Length<1)continue;
                    var matches=Regex.Matches(row.question,@"(?<![a-zA-Z])([A-D])[.．、](?![0-9])").Cast<Match>().ToList();
                    if(matches.Count!=4*row.answer.Length||string.Concat(matches.Select(m=>m.Groups[1].Value))!=string.Concat(Enumerable.Repeat("ABCD",row.answer.Length)))continue;
                    int[] starts=new int[row.answer.Length+1];starts[row.answer.Length]=row.question.Length;
                    bool bad=false;
                    if(row.answer.Length>1){
                        for(int j=0;j<row.answer.Length;j++){
                            int from=j==0?0:matches[j*4-1].Index+2;
                            var number=Regex.Matches(row.question.Substring(from,matches[j*4].Index-from),@"(?<!\d)\d{1,2}[.．、](?!\d)").Cast<Match>().LastOrDefault();
                            if(number==null){bad=true;break;}
                            starts[j]=from+number.Index;
                        }
                    }
                    if(bad)continue;
                    for(int j=0;j<row.answer.Length;j++){
                        string part=row.question.Substring(0,starts[0])+row.question.Substring(starts[j],matches[j*4].Index-starts[j]);
                        var choices=new List<string>();
                        for(int k=j*4;k<j*4+4;k++){
                            int from=matches[k].Index+matches[k].Length;
                            choices.Add(row.question.Substring(from,(k%4==3?starts[j+1]:matches[k+1].Index)-from).Trim());
                        }
                        Add(part,choices.ToArray(),row.answer[j],row.answer.Length==1?row.analysis:"",Name,"GAOKAO-Bench · "+row.year+" "+row.category+" · #"+no+"."+(j+1));
                    }
                }
            }else if(Kind=="gov"){
                foreach(string block in Regex.Split(raw.Replace("\r",""),@"(?m)^###? 第 ").Skip(1)){
                    var m=Regex.Match(block,@"(?s)^(\d+) 题.*?· (.*?)</sub>\s*(.*?)\n- \*\*A\*\*\. (.*?)\n- \*\*B\*\*\. (.*?)\n- \*\*C\*\*\. (.*?)\n- \*\*D\*\*\. (.*?)\n\s*\*\*答案\*\*：([A-D])\s*\n");
                    if(!m.Success||Id=="xc03"&&int.Parse(m.Groups[1].Value)<=10)continue;
                    string Clean(string x)=>Regex.Replace(x,@"<[^>]*>|✅","").Trim();
                    if(Regex.IsMatch(m.Value,@"(?i)!\[|<img|<svg|<table|<sup>|<sub>(?!qid)"))continue;
                    Add(Clean(m.Groups[3].Value),Enumerable.Range(4,4).Select(i=>Clean(m.Groups[i].Value)).ToArray(),m.Groups[8].Value,"",Clean(m.Groups[2].Value),r.Source+" · #"+m.Groups[1].Value);
                }
            }
        }
        if(r.Count==0)throw new InvalidDataException(Get("未找到可用的词条或试题。"));
        return r;
    }
}
