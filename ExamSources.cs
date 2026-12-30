using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

static class ExamSources {
    internal sealed class Source {
        internal string Title,Body,Url;
        internal bool Provided,Full;
    }
    internal static bool Allowed(string url){
        if(string.IsNullOrWhiteSpace(url)||url.Length>2048||url.Contains("\\")||url.Any(char.IsControl)||
            !Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!uri.IsDefaultPort||
            uri.UserInfo!=""||uri.HostNameType!=UriHostNameType.Dns||uri.IsLoopback)return false;
        var host=uri.IdnHost.TrimEnd('.');
        return host.Contains(".")&&!Regex.IsMatch(host,@"\.(localhost|local|lan|internal|home|invalid)$",RegexOptions.IgnoreCase);
    }
    internal static bool Public(IPAddress address){
        if(address.IsIPv4MappedToIPv6)address=address.MapToIPv4();
        var b=address.GetAddressBytes();
        if(address.AddressFamily==AddressFamily.InterNetworkV6)
            return (b[0]&0xe0)==0x20&&!(b[0]==0x20&&b[1]==0x02)&&!(b[0]==0x20&&b[1]==1&&b[2]==0x0d&&b[3]==0xb8);
        return b[0]>0&&b[0]<224&&b[0]!=10&&b[0]!=127&&!(b[0]==169&&b[1]==254)&&!(b[0]==172&&b[1]>=16&&b[1]<=31)&&
            !(b[0]==192&&(b[1]==168||b[1]==0))&&!(b[0]==100&&b[1]>=64&&b[1]<=127)&&!(b[0]==198&&(b[1]==18||b[1]==19));
    }
    static async Task<(string url,string text)> Read(HttpClient http,string url,bool pdf,CancellationToken ct){
        for(int i=0;i<4;i++){
            if(!Allowed(url))throw new InvalidDataException();
            var uri=new Uri(url);
            var ips=await Dns.GetHostAddressesAsync(uri.IdnHost);
            if(ips.Length==0||!ips.All(Public))throw new InvalidDataException();
            ct.ThrowIfCancellationRequested();
            using(var r=await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct)){
                if((int)r.StatusCode>=300&&(int)r.StatusCode<400&&r.Headers.Location!=null){
                    url=new Uri(uri,r.Headers.Location).AbsoluteUri;continue;
                }
                r.EnsureSuccessStatusCode();
                string mime=r.Content.Headers.ContentType?.MediaType??"";
                bool isPdf=mime=="application/pdf"||uri.AbsolutePath.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase);
                if(isPdf?!pdf:!mime.StartsWith("text/")&&!mime.Contains("xml"))throw new InvalidDataException();
                int limit=isPdf?12*1024*1024:2*1024*1024;
                if(r.Content.Headers.ContentLength>limit)throw new InvalidDataException();
                using(var input=await r.Content.ReadAsStreamAsync())
                using(var reg=ct.Register(()=>input.Dispose()))
                using(var output=new MemoryStream()){
                    int n;var buf=new byte[65536];
                    while((n=await input.ReadAsync(buf,0,buf.Length,ct))>0){
                        if(output.Length+n>limit)throw new InvalidDataException();
                        output.Write(buf,0,n);
                    }
                    var bytes=output.ToArray();
                    if(isPdf){
                        if(bytes.Length<5||Encoding.ASCII.GetString(bytes,0,5)!="%PDF-")throw new InvalidDataException();
                        var temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".pdf");
                        try{
                            File.WriteAllBytes(temp,bytes);
                            var pages=await Study.BookPages(temp,ct,_=>{});
                            return (url,string.Join("\n",pages));
                        }finally{if(File.Exists(temp))File.Delete(temp);}
                    }
                    string charset=r.Content.Headers.ContentType?.CharSet??"";
                    var encoding=Regex.IsMatch(charset,"gbk|gb2312|gb18030",RegexOptions.IgnoreCase)?Encoding.GetEncoding("GB18030"):Encoding.UTF8;
                    return (url,encoding.GetString(bytes));
                }
            }
        }
        throw new InvalidDataException();
    }
    static string Plain(string html){
        var noScripts=Regex.Replace(html??"",@"(?is)<(script|style|nav|footer|noscript)\b[^>]*>.*?</\1\s*>"," ",RegexOptions.None,TimeSpan.FromSeconds(1));
        return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(noScripts,@"<[^>]{1,4000}>"," ",RegexOptions.None,TimeSpan.FromSeconds(1))),@"\s+"," ").Trim();
    }
    internal static IEnumerable<Source> Parse(string xml,CustomExam x,string area){
        var doc=new XmlDocument{XmlResolver=null};
        using(var reader=XmlReader.Create(new StringReader(xml.TrimStart('\ufeff')),new XmlReaderSettings{
            XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=2200000}))doc.Load(reader);
        var terms=Regex.Matches(x.Name+" "+area,@"[a-zA-Z0-9+#]{2,}|[\u4e00-\u9fff]{2,}").Cast<Match>()
            .Select(m=>m.Value).Where(w=>w!="项目"&&w!="考试"&&w!="试题").ToList();
        foreach(XmlNode node in doc.SelectNodes("//item")){
            string link=node["link"]?.InnerText;
            if(!Allowed(link))continue;
            string title=Plain(node["title"]?.InnerText),summary=Plain(node["description"]?.InnerText);
            string corpus=title+" "+summary;
            if(corpus.IndexOf(x.Name,StringComparison.OrdinalIgnoreCase)<0&&!terms.Any(w=>corpus.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0))continue;
            yield return new Source{Url=link,Title=ReviewThread.Clip(title,120),Body=ReviewThread.Clip(summary,600)};
        }
    }
    internal static bool Notice(string body)=>Regex.IsMatch(ReviewThread.Clip(body,4500),
        @"(?i)access denied|verify you are human|just a moment\.\.\.|一時停止して|temporarily unavailable|under maintenance|请完成安全验证|网站维护中|系统维护中");
    internal static string Excerpt(string text,string scope){
        var words=Regex.Matches(scope,@"[\u4e00-\u9fff]{2,16}|[a-zA-Z0-9+#]{3,}").Cast<Match>().Select(m=>m.Value).Distinct().Take(24).ToList();
        text=ReviewThread.Clip(text,800000);
        var sections=Enumerable.Range(0,(text.Length+479)/480).Select(i=>new{index=i,part=text.Substring(i*480,Math.Min(480,text.Length-i*480))})
            .OrderByDescending(s=>words.Count(w=>s.part.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0)).Take(4).OrderBy(s=>s.index);
        return string.Join("\n…\n",sections.Select(s=>s.part));
    }
    internal static async Task<List<Source>> Search(CustomExam x,string area,CancellationToken ct){
        var results=new List<Source>();
        using(var http=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate})){
            http.DefaultRequestHeaders.UserAgent.ParseAdd("deepseek-study/1.0");
            var candidates=CustomExam.Lines(x.Links).Select(url=>new Source{Url=url,Title=new Uri(url).Host,Provided=true}).ToList();
            string query=x.Name+(area==""||area==x.Name?"":" "+area)+" 考试大纲 公开样题 题库";
            try{
                using(var stop=CancellationTokenSource.CreateLinkedTokenSource(ct)){
                    stop.CancelAfter(12000);
                    var page=await Read(http,"https://www.bing.com/search?format=rss&q="+Uri.EscapeDataString(query),false,stop.Token);
                    candidates.AddRange(Parse(page.text,x,area).Take(5));
                }
            }catch(Exception){ct.ThrowIfCancellationRequested();}
            int fetched=0;
            foreach(var page in candidates.GroupBy(p=>p.Url).Select(g=>g.First())){
                ct.ThrowIfCancellationRequested();
                if(page.Provided||fetched++<2){
                    try{
                        using(var stop=CancellationTokenSource.CreateLinkedTokenSource(ct)){
                            stop.CancelAfter(page.Provided?35000:9000);
                            (string url,string text) r;
                            try{r=await Read(http,page.Url,page.Provided,stop.Token);}
                            catch(HttpRequestException) when(page.Provided&&!stop.IsCancellationRequested){
                                r=await Read(http,page.Url,true,stop.Token);
                            }
                            string text=page.Provided&&r.text.StartsWith("<")==false&&!r.text.Contains("<html")?r.text:Plain(r.text);
                            if(Notice(text)){page.Body="";continue;}
                            if(text.Length>=80){
                                page.Full=true;if(!page.Provided)page.Url=r.url;
                                page.Body=Excerpt(text,area+" "+x.Scope);
                            }
                        }
                    }catch(Exception){ct.ThrowIfCancellationRequested();}
                }
                if(!string.IsNullOrWhiteSpace(page.Body)&&page.Body.Length>=35&&!Notice(page.Body)&&!results.Any(source=>source.Body==page.Body||source.Url==page.Url))results.Add(page);
            }
        }
        ct.ThrowIfCancellationRequested();return results;
    }
}
