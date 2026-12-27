using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace Winjoshzeld {
 internal sealed partial class Files {
    readonly Button[] selectors=new Button[4];
    readonly HashSet<string>[] criteria=Enumerable.Range(0,4).Select(i=>new HashSet<string>()).ToArray();
    Button allFilters;
    ContextMenu activeFilters;
    bool recursive,searchingTree,incomplete;
    bool HasCriteria {get{return criteria.Any(x=>x.Count!=0);}}
    static readonly string[] letters={"0 – 9","A – H","I – P","Q – Z","Outros"};
    static readonly string[] times={"Hoje","Ontem","Últimos 7 dias","Últimos 30 dias","Este ano","Mais de 30 dias"};
    static readonly string[] sizes={"Vazio","Até 16 KB","16 KB a 1 MB","1 MB a 128 MB","128 MB a 1 GB","Acima de 1 GB"};
    static string Bucket(Entry x,int index){
        if(index==0){
            char c=x.SearchName.Length==0?' ':x.SearchName[0];
            return letters[Char.IsDigit(c)?0:c<'a'||c>'z'?4:c<='h'?1:c<='p'?2:3];
        }
        if(index==2)return x.Folder?"Pastas":x.Kind=="Arquivo"?"Sem extensão":"."+x.Kind.ToLowerInvariant();
        long b=x.Bytes;
        return b<0?"":sizes[b==0?0:b<=16384?1:b<=1048576?2:b<=134217728?3:b<=1073741824?4:5];
    }
    bool MatchesColumns(Entry x,DateTime today){
        for(int i=0;i<4;i++){
            var values=criteria[i];if(values.Count==0)continue;
            if(i!=1){if(!values.Contains(Bucket(x,i)))return false;continue;}
            int days=(today-x.Date.Date).Days;
            if(x.Date==default(DateTime)||!(days==0&&values.Contains(times[0])||days==1&&values.Contains(times[1])||
                days>=0&&days<7&&values.Contains(times[2])||days>=0&&days<30&&values.Contains(times[3])||
                x.Date.Year==today.Year&&values.Contains(times[4])||days>=30&&values.Contains(times[5])))return false;
        }
        return true;
    }
    void ShowCriteria(){
        if(allFilters==null)return;
        int count=criteria.Sum(c=>c.Count);
        allFilters.Content=(recursive?"Subpastas":"Filtros")+(count==0?"":" · "+count)+" ▾";
        allFilters.Foreground=recursive||count>0?UI.Accent:UI.Fg;
        AutomationProperties.SetName(allFilters,"Filtros avançados, "+count+" opções"+(recursive?", incluindo subpastas":""));
        for(int i=0;i<4;i++){
            bool on=criteria[i].Count>0;
            selectors[i].Content=on?"◆":"▾";selectors[i].Foreground=on?UI.Accent:UI.Gold;
            AutomationProperties.SetName(selectors[i],"Filtrar "+labels[i]+(on?", ativo":""));
        }
    }
    MenuItem Option(string label,Action act){
        var item=new MenuItem{Header=label.Replace("_","__")};
        item.Click+=delegate{act();};return item;
    }
    void ColumnChoices(ItemsControl menu,int index){
        var values=criteria[index];
        var reset=Option("Limpar filtro de "+labels[index].ToLowerInvariant(),delegate{values.Clear();Filter();});
        reset.IsEnabled=values.Count>0;menu.Items.Add(reset);
        var asc=Option("Ordem crescente",delegate{sort=index;descending=false;Filter();});
        var desc=Option("Ordem decrescente",delegate{sort=index;descending=true;Filter();});
        menu.Items.Add(asc);menu.Items.Add(desc);menu.Items.Add(new Separator());
        var options=index==0?letters:index==1?times:index==3?sizes:
            rows.Select(x=>Bucket(x,2)).Concat(values).Distinct().OrderBy(s=>s,logical).ToArray();
        foreach(string key in options){
            var opt=Option(key,delegate{
                if(!values.Remove(key))values.Add(key);
                Filter();
            });
            opt.IsCheckable=true;opt.IsChecked=values.Contains(key);opt.StaysOpenOnClick=true;
            menu.Items.Add(opt);
        }
    }
    void FilterMenu(Button target,int index){
        if(activeFilters!=null)activeFilters.IsOpen=false;
        var menu=activeFilters=UI.Menu();
        menu.Closed+=delegate{if(menu==activeFilters)activeFilters=null;};
        if(index>=0)ColumnChoices(menu,index);
        else{
            var deep=Option("Incluir subpastas",delegate{SetTree(!recursive);});
            deep.IsCheckable=true;deep.IsChecked=recursive;deep.IsEnabled=current!=null&&(!loading||searchingTree);
            menu.Items.Add(deep);
            menu.Items.Add(Option("Limpar todos os filtros",ClearFilters));
            menu.Items.Add(new Separator());
            for(int i=0;i<4;i++){
                int col=i;
                var parent=new MenuItem{Header=labels[i]+(criteria[i].Count>0?"  ◆":"")};
                parent.Items.Add(new MenuItem{Header="…"});
                parent.SubmenuOpened+=delegate{parent.Items.Clear();ColumnChoices(parent,col);};
                menu.Items.Add(parent);
            }
            menu.Items.Add(new Separator());
            menu.Items.Add(Option("Exemplo  ·  *.txt OR *.pdf",delegate{filter.Text="*.txt OR *.pdf";filter.Focus();filter.SelectAll();}));
            menu.Items.Add(Option("Exemplo  ·  tamanho:>1MB data:hoje",delegate{filter.Text="tamanho:>1MB data:hoje";filter.Focus();filter.SelectAll();}));
        }
        menu.PlacementTarget=target;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
    }
    void SetTree(bool enable){
        if(current==null||busy||loading&&!searchingTree)return;
        recursive=enable;queuedRefresh=0;ShowCriteria();
        LoadLocation(current,0,ReadSource.Operation);
    }
    void ClearFilters(){
        foreach(var group in criteria)group.Clear();
        bool hadText=filter.Text.Length>0;
        filter.Clear();
        if(recursive)SetTree(false);
        else if(!hadText&&!loading)Filter();
    }
    sealed class TreeResult {
        public List<Entry> Items=new List<Entry>();
        public bool Incomplete;
    }
    static TreeResult SearchTree(string root,bool hidden,CancellationToken token){
        var paths=new Stack<string>();paths.Push(root);
        var result=new TreeResult();
        string prefix=root.TrimEnd('\\')+"\\";
        while(paths.Count>0){
            token.ThrowIfCancellationRequested();
            string dir=paths.Pop();
            List<Entry> entries;
            try{entries=Enumerate(dir,hidden,token);}
            catch(UnauthorizedAccessException){if(dir==root)throw;result.Incomplete=true;continue;}
            catch(IOException){if(dir==root)throw;result.Incomplete=true;continue;}
            foreach(var entry in entries){
                token.ThrowIfCancellationRequested();
                if(result.Items.Count>=50000){result.Incomplete=true;return result;}
                if(entry.Folder&&!entry.Link)paths.Push(entry.Path);
                if(dir!=root)entry.ParentLabel=dir.Substring(prefix.Length);
                result.Items.Add(entry);
            }
        }
        return result;
    }
 }
}