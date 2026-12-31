using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using static Lang;
using static Art;
using Map=System.Collections.Generic.Dictionary<string,object>;

static class WordImport {
    internal sealed class Preview {
        internal List<Lexeme> Items=new List<Lexeme>();
        internal Dictionary<string,string> Marks=new Dictionary<string,string>();
        internal int Skipped;
        internal HashSet<string> Learned=new HashSet<string>();
        internal Dictionary<string,string> Schedule=new Dictionary<string,string>();
    }
    const int Limit=32*1024*1024;
    internal static readonly string Site=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"TypeWords\site");
    static string TextOf(Stream source){
        using(var data=new MemoryStream()){
            var block=new byte[81920];int read;
            while((read=source.Read(block,0,block.Length))>0){
                if(data.Length+read>Limit)throw new InvalidDataException(Get("单个文件限 32 MB。"));
                data.Write(block,0,read);
            }
            return new UTF8Encoding(false,true).GetString(data.GetBuffer(),0,(int)data.Length);
        }
    }
    internal static string Read(string path){
        using(var file=File.OpenRead(path)){
            bool zip=System.IO.Path.GetExtension(path).Equals(".zip",StringComparison.OrdinalIgnoreCase);
            if(file.Length>Limit)throw new InvalidDataException(Get("单个文件限 32 MB。"));
            if(!zip)return TextOf(file);
            // Never extract archive paths or read audio and other unrelated entries.
            using(var archive=new ZipArchive(file,ZipArchiveMode.Read)){
                var entries=archive.Entries.Where(e=>e.FullName=="data.json").Take(2).ToList();
                if(entries.Count!=1)throw new InvalidDataException(Get("请选择含有唯一 data.json 的 TypeWords 备份。"));
                if(entries[0].Length>Limit)throw new InvalidDataException(Get("单个文件限 32 MB。"));
                using(var stream=entries[0].Open())return TextOf(stream);
            }
        }
    }
    internal static Preview FromFile(string path,bool ja)=>Parse(Read(path),ja,ja?null:Site);
    internal static string[] Columns(string line){
        if(line.Contains('\t'))return line.Split('\t');
        if(line.Contains('|')&&!line.StartsWith("\""))return line.Split('|');
        if(!line.Contains(',')&&!line.Contains('，'))return Regex.Split(line.Trim(),@"\s+");
        char delimiter=line.Contains(',')?',':'，';
        var parts=new List<string>();var text=new StringBuilder();bool quote=false;
        for(int i=0;i<line.Length;i++){
            char c=line[i];
            if(c=='"'){
                if(quote&&i+1<line.Length&&line[i+1]=='"'){text.Append(c);i++;}
                else quote=!quote;
            }else if(!quote&&c==delimiter){parts.Add(text.ToString());text.Clear();}
            else text.Append(c);
        }
        if(quote)return new string[0];
        parts.Add(text.ToString());return parts.ToArray();
    }
    internal static Preview Parse(string raw,bool ja,string site=null){
        var view=new Preview();var keys=new HashSet<string>();
        var marked=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        void Mark(string word,string flag){
            if(!marked.TryGetValue(word,out var old))marked[word]=flag;
            else if(!old.Contains(flag))marked[word]=old+" "+flag;
        }
        string Trim(string text,int max){
            var s=Regex.Replace(text??"",@"[\s\p{Cc}]+"," ").Trim();return s.Length<=max?s:s.Substring(0,max);
        }
        void Add(string term,string read,string meaning,string sample,string ipa,string form,string flag){
            var w=new Lexeme{Text=Trim(term,121),Meaning=Trim(meaning,320),Reading=ja?Kana.Hira(Trim(read,121)):"",
                Sample=Trim(sample,370),Ipa=ja?"":LearnerIpa.Filter(term,Trim(ipa,110)),Form=ja?Kana.Hira(Trim(form,100)):""};
            if(w.Text==""||w.Text.Length>120||w.Meaning==""||
                (ja?(!Regex.IsMatch(w.Reading,@"^[ぁ-ゖー]{1,120}$")||w.Form!=""&&!Regex.IsMatch(w.Form,@"^[ぁ-ゖー]+$")):
                !Regex.IsMatch(w.Text,@"^[a-zA-ZÀ-ÖØ-öø-ÿ][a-zA-ZÀ-ÖØ-öø-ÿ0-9'’. &()…-]*$"))||!keys.Add(w.Key)){view.Skipped++;return;}
            if(view.Items.Count>=12000)throw new InvalidDataException(Get("一次最多导入 12000 词。"));
            view.Items.Add(w);if(flag!="")view.Marks[w.Key]=flag;
        }
        string Field(Map map,params string[] keys1){
            foreach(string name in keys1)if(map.TryGetValue(name,out object value)&&value is string v&&v.Trim()!="")return v.Trim();
            return "";
        }
        var serializer=new JavaScriptSerializer{MaxJsonLength=Limit,RecursionLimit=40};
        // TypeWords removes built-in entries on export. Only use a matching local catalog entry.
        object[] catalog=null;
        var restored=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void RestoreBook(Map book){
            if(site==null||Field(book,"language")!="en"||!book.TryGetValue("length",out var size)||!(size is int count)||count<=0||
                !book.TryGetValue("words",out var words)||!(words is object[] empty)||empty.Length!=0||
                !book.TryGetValue("system",out var system)||!Equals(system,false)||
                !book.TryGetValue("custom",out var custom)||!Equals(custom,false))return;
            string manifest=System.IO.Path.Combine(site,"list","word.json");
            var error=Get("备份省略了词条，请安装对应版本的 TypeWords 离线词典后重试。");
            if(!File.Exists(manifest))throw new InvalidDataException(error);
            if(catalog==null)catalog=serializer.DeserializeObject(Read(manifest)) as object[]??Array.Empty<object>();
            var match=catalog.OfType<Map>().FirstOrDefault(m=>new[]{"url","enName","language","length","version","id"}.All(k=>
                book.TryGetValue(k,out var a)&&m.TryGetValue(k,out var b)&&Equals(a,b)));
            string file=match==null?"":Field(match,"url");
            if(!Regex.IsMatch(file,@"\A[A-Za-z0-9_-]+\.json\z"))throw new InvalidDataException(error);
            if(!restored.Add(file))throw new InvalidDataException(error);
            string source=System.IO.Path.Combine(site,"dicts","en","word",file);
            if(!File.Exists(source)||!(serializer.DeserializeObject(Read(source)) is object[] items)||items.Length!=count)
                throw new InvalidDataException(error);
            book["words"]=items;
        }
        void Walk(object node,string flag,int depth){
            if(depth>14)return;
            if(node is object[] nodes){foreach(var item in nodes)Walk(item,flag,depth+1);return;}
            if(node is string name&&flag!=""){Mark(name.Trim(),flag);return;}
            if(!(node is Map d))return;
            var category=Field(d,"enName","id");
            if(!ja&&d.TryGetValue("words",out var contained)&&contained is object[] entries&&
               d.TryGetValue("lastLearnIndex",out var index)&&index is int learned&&learned>0){
                foreach(var seen in entries.Take(learned).OfType<Map>()){
                    string prev=Field(seen,"word");
                    if(prev!="")view.Learned.Add(Lexeme.Normalize(prev));
                }
            }
            if(category=="wordWrong")flag="weak";
            if(category=="wordCollect")flag="star";
            if(category=="wordKnown")flag="master";
            string term=Field(d,"word","Word","Text","text","term");
            if(term!=""){
                string meaning=Field(d,"meaning","Meaning","translation","trans","zh","cn");
                string sample=Field(d,"example","Sample","sample");
                if(d.TryGetValue("trans",out var tr)&&tr is object[] parts)
                    meaning=string.Join("；",parts.OfType<Map>().Select(a=>Field(a,"cn","zh","meaning")).Where(x=>x!="").Take(3));
                if(d.TryGetValue("sentences",out var se)&&se is object[] examples)
                    sample=examples.OfType<Map>().Select(a=>Field(a,"c","en","sentence")).FirstOrDefault()??sample;
                if(flag!="")Mark(term,flag);
                if(!ja){
                    var tracker=d;
                    foreach(var k in new[]{"fsrs","card","review"})if(d.TryGetValue(k,out var obj)&&obj is Map m&&m.ContainsKey("due"))tracker=m;
                    if(DateTimeOffset.TryParse(Field(tracker,"due"),System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal,out var due)&&due.Year>=2000&&due.Year<2100){
                        view.Schedule[Lexeme.Normalize(term)]=due.ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd HH:mm",System.Globalization.CultureInfo.InvariantCulture);
                        view.Learned.Add(Lexeme.Normalize(term));
                    }
                }
                Add(term,Field(d,"Reading","reading","kana"),meaning,sample,Field(d,"Ipa","ipa","phonetic1","phonetic0"),Field(d,"Form","form"),flag);return;
            }
            foreach(var pair in d){
                string label=pair.Key.ToLowerInvariant();
                var group=Regex.IsMatch(label,"wrong|error|mistake|错词")?"weak":Regex.IsMatch(label,"collect|star|favor|收藏")?"star":
                    Regex.IsMatch(label,"ignore|master|knownwords|已掌握")?"master":flag;
                if(group!=""||Regex.IsMatch(label,@"^(dicts?|dictlist|booklist|worddicts?|books?|items|list|words?|data|state|entries|wordlist|customdicts?|learning|sdata|[0-9]+)$"))Walk(pair.Value,group,depth+1);
            }
        }
        raw=raw.TrimStart('\ufeff',' ','\t','\r','\n');
        if(raw.StartsWith("[")||raw.StartsWith("{")){
            var root=serializer.DeserializeObject(raw);
            Map Sub(Map map,string key)=>map!=null&&map.TryGetValue(key,out var v)?v as Map:null;
            var wordData=Sub(Sub(Sub(Sub(root as Map,"val"),"dict"),"val"),"word");
            if(!ja&&wordData!=null&&wordData.TryGetValue("bookList",out var list)&&list is object[] books){
                // Preserve the source order for progress. System lists only supplement the main books.
                foreach(var book in books.OfType<Map>().OrderBy(b=>b.TryGetValue("system",out var sys)&&Equals(sys,true))){
                    RestoreBook(book);
                    Walk(book,"",0);
                    book.Remove("words");
                }
            }else Walk(root,"",0);
            foreach(var w in view.Items)if(marked.TryGetValue(w.Text,out string flag))view.Marks[w.Key]=flag;
        }else{
            foreach(var line in raw.Split('\n')){
                if(string.IsNullOrWhiteSpace(line))continue;
                var c=Columns(line.Trim());string Cell(int i)=>i<c.Length?c[i].Trim():"";
                if(Cell(0).ToLowerInvariant()=="word"&&Regex.IsMatch(Cell(1),"meaning|reading|释义",RegexOptions.IgnoreCase))continue;
                Add(Cell(0),Cell(1),Cell(ja?2:1),Cell(ja?3:2),Cell(3),Cell(4),"");
            }
        }
        return view;
    }
    internal static void Merge(WordPlan p,WordBook dest,Preview view,bool includeProgress){
        var seen=new HashSet<string>(dest.Items.Select(w=>w.Key));
        foreach(var w in view.Items){
            if(seen.Add(w.Key))dest.Items.Add(w);
            if(p.History.ContainsKey(w.Key))continue;
            if(includeProgress&&view.Learned.Contains(w.Key)){
                var imported=p.State(w,true);
                imported.First="import";
                imported.Due=view.Schedule.TryGetValue(w.Key,out var due)?due:Store.Now();
            }
            if(view.Marks.TryGetValue(w.Key,out var mark)){
                var record=p.State(w,true);record.Star=mark.Contains("star");record.Mastered=mark.Contains("master");record.Weak=mark.Contains("weak")&&!record.Mastered;
            }
        }
        p.Book=dest.Name;p.Start=0;
    }
    internal static string Export(IEnumerable<Lexeme> items,bool ja){
        string Cell(string value){
            string plain=Regex.Replace(value??"",@"[\r\n\t]"," ").Trim();
            if(Regex.IsMatch(plain,@"^[=+\-@]"))plain="'"+plain;
            return "\""+plain.Replace("\"","\"\"")+"\"";
        }
        return (ja?"word,reading,meaning,example,form":"word,meaning,example,ipa")+"\r\n"+
            string.Join("\r\n",items.Select(w=>string.Join(",",(ja?new[]{w.Text,w.Reading,w.Meaning,w.Sample,w.Form}:new[]{w.Text,w.Meaning,w.Sample,w.Ipa}).Select(Cell))));
    }
}
partial class Study {
    void WordLibrary(WordPlan p){
        Modal(Get("词库管理"),s=>{
            var active=p.Active(data);var name=Field("",38);var content=Area("",240000,105);
            var preview=T("",14,blue);var filename=T("",13,muted);
            WordImport.Preview pendingWords=null;
            string path="";
            var progress=new CheckBox{Content=T(Get("导入上次进度")),IsChecked=false,Visibility=Visibility.Collapsed};
            var apply=WB("确认导入",()=>{
                if(pendingWords==null||pendingWords.Items.Count==0)return;
                string label=name.Text.Trim();
                if(label==""||label.Length>38){s.Note.Text=Get("请填写词库名称。");return;}
                var dest=p.Books.FirstOrDefault(b=>b.Name.Equals(label,StringComparison.OrdinalIgnoreCase));
                if(dest==null&&p.Available(data).Any(b=>b.Name.Equals(label,StringComparison.OrdinalIgnoreCase)||Get(b.Name)==label)){
                    s.Note.Text=Get("请换一个词库名称。");return;
                }
                if(p.Books.Sum(b=>b.Items.Count)+pendingWords.Items.Count>60000){s.Note.Text=Get("词库总量已达上限。");return;}
                if(dest==null){dest=new WordBook{Name=label};p.Books.Add(dest);}
                WordImport.Merge(p,dest,pendingWords,progress.IsChecked==true);Save();s.Close();
            },true);
            void Reset(){apply.IsEnabled=false;pendingWords=null;preview.Text="";progress.IsChecked=false;progress.Visibility=Visibility.Collapsed;}
            Reset();
            name.TextChanged+=(a,e)=>Reset();
            content.TextChanged+=(a,e)=>{path="";filename.Text="";Reset();};
            void Pick(bool type){
                var dlg=new OpenFileDialog{Filter=p.Ja?"TXT · CSV · JSON|*.txt;*.csv;*.tsv;*.json":
                    "TXT · CSV · JSON · ZIP|*.txt;*.csv;*.tsv;*.json;*.zip"};
                if(type){
                    var folder=System.IO.Path.Combine(WordImport.Site,@"dicts\en\word");
                    if(Directory.Exists(folder))dlg.InitialDirectory=folder;
                }
                if(dlg.ShowDialog(s.Window)!=true)return;
                Reset();content.Clear();path=dlg.FileName;filename.Text=System.IO.Path.GetFileName(path);
                name.Text=CutText(System.IO.Path.GetFileNameWithoutExtension(path),38);
            }
            var buttons=Wrap(WB("选择文件",()=>Pick(false)));
            if(!p.Ja)buttons.Children.Add(WB("TypeWords",()=>Pick(true)));
            var check=WB("预览",()=>s.Run(async ct=>{
                Reset();
                var text=content.Text;string selected=path;
                WordImport.Preview result;
                try{result=await Task.Run(()=>selected==""?WordImport.Parse(text,p.Ja):WordImport.FromFile(selected,p.Ja),ct);}
                catch(InvalidDataException){throw;}
                catch(Exception){throw new InvalidDataException(Get("无法读取，请检查格式和 UTF-8 编码。"));}
                ct.ThrowIfCancellationRequested();
                var existing=p.Books.FirstOrDefault(b=>b.Name.Equals(name.Text.Trim(),StringComparison.OrdinalIgnoreCase));
                var used=new HashSet<string>(existing?.Items.Select(x=>x.Key)??Enumerable.Empty<string>());
                int add=result.Items.Count(x=>!used.Contains(x.Key));
                pendingWords=result;
                int learned=result.Items.Count(x=>result.Learned.Contains(x.Key));
                progress.Visibility=VisibleIf(learned>0);progress.Content=T(Get("导入上次进度")+"  "+learned+"  ·  "+Get("无日期的词将加入到期复习。"));
                preview.Text=Format("新增 {0} 词，重复或无效 {1} 条，识别标记 {2} 个。",add,result.Items.Count-add+result.Skipped,result.Marks.Count)+"\n"+
                    string.Join("\n",result.Items.Take(3).Select(x=>x.Text+" "+x.Reading+"  "+CutText(x.Meaning,42)));
                apply.IsEnabled=result.Items.Count>0;
            }));
            var export=WB("导出 CSV",()=>{
                var target=new SaveFileDialog{Filter="CSV|*.csv",FileName="vocabulary.csv"};
                if(target.ShowDialog(s.Window)!=true)return;
                try{File.WriteAllText(target.FileName,WordImport.Export(active.Items,p.Ja),new UTF8Encoding(true));s.Note.Text=Get("已保存");}
                catch(Exception){s.Note.Text=Get("保存失败");}
            });
            s.Add(Pair(Short(Get(active.Name),17,ink,true,310),export),T(Get("新建词库或追加到同名自建词库"),16,ink,true),name,
                T(Get(p.Ja?"每行填写 日文|假名|释义|例句|て形假名，后两项可省略。":"每行填写 英文|释义|例句|音标，后两项可省略。"),14,muted),
                content,buttons,filename,T(Get("只导入可识别词条和标记，保留本机进度。文件不会上传。"),13,muted),preview,progress,Wrap(check,apply));
        },740,700);Draw();
    }
}
