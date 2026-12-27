using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

// Short-lived per-account search index. Plaintext never goes to a SQLite file.
// Only the application supplies SQL. Even a model-initiated lookup binds plain keywords.
sealed class Recall:IDisposable {
    const string lib="winsqlite3.dll";
    [DllImport(lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_open16(string filename,out IntPtr db);
    [DllImport(lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int size,out IntPtr stmt,IntPtr tail);
    [DllImport(lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_bind_text16(IntPtr stmt,int index,string text,int size,IntPtr cleanup);
    [DllImport(lib)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(lib)] static extern int sqlite3_reset(IntPtr stmt);
    [DllImport(lib)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int col);
    [DllImport(lib)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(lib)] static extern int sqlite3_close(IntPtr db);
    IntPtr db;
    static void Ok(int rc){if(rc!=0)throw new InvalidOperationException("本地检索暂不可用。");}
    public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
    IntPtr Prepare(string sql){
        Ok(sqlite3_prepare16_v2(db,sql,-1,out var stmt,IntPtr.Zero));return stmt;
    }
    static void Bind(IntPtr stmt,int n,string text)=>Ok(sqlite3_bind_text16(stmt,n,text,-1,new IntPtr(-1)));
    static string Cut(string text,int n)=>string.IsNullOrEmpty(text)?"":text.Length<=n?text:text.Substring(0,char.IsHighSurrogate(text[n-1])?n-1:n)+"…";
    static void Done(IntPtr stmt){if(sqlite3_step(stmt)!=101)throw new InvalidOperationException("本地检索失败。");}
    void Fill(Data d,Lesson c,bool wide){
        Ok(sqlite3_open16(":memory:",out db));
        foreach(string sql in new[]{"PRAGMA temp_store=MEMORY","CREATE TABLE records(content TEXT)","BEGIN"}){
            var command=Prepare(sql);try{Done(command);}finally{sqlite3_finalize(command);}
        }
        var insert=Prepare("INSERT INTO records VALUES(?)");
        void Add(string s){Bind(insert,1,Cut(s,210));Done(insert);Ok(sqlite3_reset(insert));}
        try{
            d.CleanMemory();
            if(!d.NoMemory)foreach(var m in d.ShortMemory.Concat(d.Memories)){
                if(m.Kind=="学习背景"&&!wide)continue;
                Add(m.Kind+" "+m.Text);
            }
            foreach(var lesson in d.Chats){
                if(!wide&&(lesson.Subject!=c.Subject||lesson.Grade!=c.Grade&&!(c.Grade<=12&&lesson.Grade==c.Grade-1)))continue;
                var r=lesson.Summary;
                string prefix=Learning.Grades[lesson.Grade-1]+" "+lesson.Subject+" ";
                if(r!=null){
                    Add(prefix+"计划 "+r.next.topic+" "+r.next.goal);
                    Add(prefix+"进度 "+r.topic+" "+r.summary);
                    foreach(var p in r.points)Add(prefix+p.name+" "+p.status+" "+Cut(p.evidence,75)+" "+p.note);
                }
                if(wide)foreach(var t in lesson.Turns.Where(t=>t.role=="user"))Add(prefix+"提问 "+t.content);
            }
            foreach(var p in d.Papers.Where(x=>x.Result!=null&&(wide||x.Grade==c.Grade))){
                if(wide)Add(p.Title()+" 成绩 "+p.Right()+"/"+p.Size+" "+p.Result.summary);
                foreach(var q in p.Items.Where(x=>x.Wrong()&&(wide||x.subject==c.Subject))){
                    if(!d.NoMemory&&!string.IsNullOrWhiteSpace(q.Mistake))
                        Add(q.subject+" 错题 "+Cut(q.topic,30)+" 错因（学生自述）"+Cut(q.Mistake,95)+" 原题 "+Cut(q.q,65));
                    else if(wide)Add(q.subject+" 错题 "+q.topic+" "+q.q);
                }
            }
        }finally{sqlite3_finalize(insert);}
        var commit=Prepare("COMMIT");try{Done(commit);}finally{sqlite3_finalize(commit);}
    }
    public static string Search(Data d,Lesson c,string text,bool wide){
        var keys=new List<string>();
        if(!d.NoMemory&&Regex.IsMatch(text,"喜欢|兴趣|爱好"))keys.Add("兴趣");
        if(!d.NoMemory&&Regex.IsMatch(text,"性格|习惯|偏好|怎么讲"))keys.AddRange(new[]{"偏好","习惯","性格"});
        if(wide&&!d.NoMemory&&Regex.IsMatch(text,"国家|地区|日期|时间|哪天|几月|什么时候|备考|课程|考试"))keys.Add("学习背景");
        if(Regex.IsMatch(text,"上次|进度|计划|接着学|复习|学到哪"))keys.AddRange(new[]{"计划","进度"});
        if(Regex.IsMatch(text,"错题|错因|考试|得分|成绩"))keys.AddRange(new[]{"成绩","错题"});
        if(wide&&text.Length<=20)keys.Add(text);
        foreach(Match hit in Regex.Matches(Cut(text,150),@"[A-Za-z0-9]{2,}|[\u4e00-\u9fff]{2,}")){
            var word=hit.Value;
            if(word.Length<=6)keys.Add(word);
            for(int n=0;n<word.Length-1;n++)keys.Add(word.Substring(n,2));
        }
        var terms=keys.Where(k=>!string.IsNullOrWhiteSpace(k)&&!new[]{"我的","什么","怎么","为什么","这个","不能","可以","一个","请问","知道","不会","学习","一道","问题"}.Contains(k)).Distinct().Take(12).ToArray();
        if(terms.Length==0)return "";
        using(var index=new Recall()){
            index.Fill(d,c,wide);
            string score=string.Join("+",terms.Select(k=>"(instr(lower(content),lower(?))>0)"));
            var query=index.Prepare("SELECT DISTINCT content,("+score+") AS score FROM records WHERE score>0 ORDER BY score DESC,rowid ASC LIMIT "+(wide?5:2));
            try{
                for(int i=0;i<terms.Length;i++)Bind(query,i+1,terms[i]);
                var list=new List<string>();int rc;
                while((rc=sqlite3_step(query))==100)list.Add(Marshal.PtrToStringUni(sqlite3_column_text16(query,0)));
                if(rc!=101)throw new InvalidOperationException("未能检索学习记录。");
                return Cut(string.Join("\n",list),wide?750:250);
            }finally{sqlite3_finalize(query);}
        }
    }
    public static string Context(Data d,Lesson c,string question,bool report){
        var pieces=new List<string>();
        if(!c.Social()&&(c.Turns.Count==0||report)){
            var last=Learning.Done(d,c.Subject).FirstOrDefault()?.Summary;
            if(last!=null)pieces.Add("上次："+Cut(last.summary,80)+" 下段："+Cut(last.next.topic+" "+last.next.goal,100));
            if(last==null&&c.Grade>1&&c.Grade<=12){
                var review=d.Chats.Where(l=>l.Subject==c.Subject&&l.Grade==c.Grade-1&&l.Summary!=null)
                    .SelectMany(l=>l.Summary.points).Where(p=>p.status=="需巩固").Select(p=>p.name).Distinct().Take(3);
                if(review.Any())pieces.Add("上学年待巩固："+Cut(string.Join("、",review),90));
            }
        }
        if(!report&&!string.IsNullOrEmpty(question)&&question.Length>1){
            string hits=Search(d,c,question,false);
            if(hits!="")pieces.Add(hits);
        }
        return string.Join("\n",pieces);
    }
    public static IEnumerable<Turn> Recent(Lesson c,bool report){
        if(report)return c.Turns.Count<=48?c.Turns:c.Turns.Take(2).Concat(c.Turns.Skip(c.Turns.Count-46));
        int count=c.Social()?6:8;
        var tail=c.Turns.Skip(Math.Max(0,c.Turns.Count-count)).ToList();
        if(!c.Social()&&c.Turns.Count>count)tail.InsertRange(0,c.Turns.Take(2));
        return tail.Select((t,i)=>i>=tail.Count-2?t:new Turn(t.role,Cut(t.content,480)));
    }
}
