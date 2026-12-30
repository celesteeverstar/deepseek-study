using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static Art;

public class LibraryDocument {
    public string Title="",Body="";
    public override string ToString()=>Title;
}
public partial class Data {
    // Legacy flag retained for voice processing. Teaching requests use the selected API.
    public bool LocalOnly;
    public List<LibraryDocument> Library=new List<LibraryDocument>();
}
partial class Study {
    Grid LibraryPanel(){
        data.CleanMemory();
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        void Item(int col,int icon,string title,string detail,Action open){
            var heading=Row(Icon(icon,blue,19),M(T(title,16,ink,true),9));
            var caption=Col(heading,M(T(detail,13,muted),0,6));
            var button=Btn(Pair(caption,Icon(6,blue,16)),open,white,17,14,edge,true);
            Grid.SetColumn(button,col);
            grid.Children.Add(M(button,col==0?0:7,0,col==0?7:0));
        }
        Item(0,15,Lang.Get("个人记忆"),data.NoMemory?Lang.Get("已暂停使用 · 管理记忆"):Lang.Format("长期 {0} 条    短期 {1} 条",data.Memories.Count,data.ShortMemory.Count),()=>Go(8));
        Item(1,3,Lang.Get("本地学习库"),data.Library.Count>0?Lang.Get("查看学习库"):Lang.Get("暂无导入资料"),OpenLibrary);
        grid.Children[1].IsEnabled=data.Library.Count>0;
        return grid;
    }
    void OpenLibrary(){
        if(data.Library.Count==0)return;
        Modal(Lang.Get("本地学习库"),s=>{
            var files=data.Library.ToArray();
            var choose=new ComboBox{ItemsSource=files,SelectedIndex=0,Padding=new Thickness(9),FontSize=15};
            var search=Field("",100);
            var body=Area("",2000000,400);body.IsReadOnly=true;body.FontSize=15;
            void DrawDoc(){
                var term=search.Text.Trim();
                choose.IsEnabled=term=="";
                var current=choose.SelectedItem as LibraryDocument;
                body.Text=term==""?current?.Body??"":string.Join("\n\n",files.Select(f=>{
                    var hits=f.Body.Split('\n').Where(line=>line.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).ToList();
                    return hits.Count==0?"":"【"+f.Title+"】\n"+string.Join("\n",hits);
                }).Where(t=>t!=""));
                if(body.Text=="")body.Text=Lang.Get("没有匹配的内容。");
                body.ScrollToHome();
            }
            choose.SelectionChanged+=(a,b)=>DrawDoc();search.TextChanged+=(a,b)=>DrawDoc();
            s.Add(choose,T(Lang.Get("搜索全部资料，清空关键词后返回原文"),13,muted),search,body);
            DrawDoc();
        },680,840);
    }
}
