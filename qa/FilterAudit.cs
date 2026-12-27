using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
namespace Winjoshzeld {
 internal static partial class Audit {
    static void FilterChecks(){
        var root=Directory.CreateDirectory(Path.Combine(Root,"filters-"+Prefs.Theme)).FullName;
        var nested=Directory.CreateDirectory(Path.Combine(root,"Pasta 2")).FullName;
        Directory.CreateDirectory(Path.Combine(root,"Pasta 10"));
        File.WriteAllText(Path.Combine(nested,"alvo-interno.txt"),"deep");
        string[] names={"arquivo 1.txt","arquivo 10.txt","arquivo 2.txt","Ação final.csv","ensaio1.log","ensaio2.TXT","outra2.txt","semextensao","leia.md"};
        foreach(string name in names){
            var path=Path.Combine(root,name);
            File.WriteAllText(path,new string('a',name=="arquivo 10.txt"?2048:8));
            File.SetLastWriteTime(path,name=="arquivo 10.txt"?new DateTime(2026,12,22):new DateTime(2025,12,10));
        }
        foreach(string dir in Directory.GetDirectories(root))Directory.SetLastWriteTime(dir,new DateTime(2025,1,1));
        var w=new Files(root);UI.Chrome(w);Locate(w);w.Show();w.Activate();Ready(w);
        var list=Field<ListBox>(w,"list");var filter=Field<TextBox>(w,"filter");
        Check(Row(list,0)=="Pasta 2"&&Row(list,1)=="Pasta 10","pastas em ordem natural");
        Action<string,int> query=delegate(string text,int count){
            filter.Text=text;
            Check(list.Items.Count==count,"consulta ["+text+"] esperado="+count+" real="+list.Items.Count);
        };
        query("arquivo",3);Check(Row(list,1)=="arquivo 2.txt"&&Row(list,2)=="arquivo 10.txt","ordem lógica numérica");
        query("  ArQuIvO  ",3);query("arquivo 2",1);query("AÇÃO",1);query("acao",1);query(".txt",5);query("*.txt",5);
        query("?rquivo",0);query("?rquivo*",3);query("Pasta",2);query("alvo-interno",0);
        query("System.Size:>1kb",1);query("System.DateModified:>=2026-12-20",1);query("tipo:txt",5);query("arquivo OR ensaio",5);
        query("ext:.txt AND tamanho:>=2KB",1);query("data:20/12/2026..27/12/2026",1);query("NOT tipo:pasta",9);
        query("\"Ação final\"",1);query("nome:\"acao final\"",1);query("*.txt tamanho:8..1024",4);
        query("*.txt NOT ensaio",4);query("tamanho:>abc",0);Check(Field<string>(w,"filterError")!=null,"consulta inválida sinalizada");
        query("tamanho:99999999999999999999999999999999gb",0);query("data:40/12/2026",0);query("",11);
        var selectors=Field<Button[]>(w,"selectors");
        for(int i=0;i<4;i++){
            var b=selectors[i];Check(b.IsVisible&&b.ActualWidth>0&&AutomationProperties.GetAutomationId(b)=="Files.Filter."+i,"acesso ao cabeçalho "+i);
            Click(b);var box=Field<ContextMenu>(w,"activeFilters");
            Check(box.IsOpen&&box.Items.Count>4,"menu da coluna "+i);
            if(i==2){
                Menu(box.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,".txt")));
                Check(list.Items.Count==5,"filtro da coluna tipo");
                Menu(box.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,".csv")));
                Check(list.Items.Count==6,"união de tipos");
            }else if(i==3){
                Menu(box.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,"Até 16 KB")));
                Check(list.Items.Count==6,"interseção das colunas");
            }
            box.IsOpen=false;Wait(80);
        }
        query("arquivo",3);filter.Focus();PressKey(w,Key.F5,ModifierKeys.None);
        Check(list.Items.Count==3&&filter.IsKeyboardFocused,"F5 mantém filtro combinado");
        PressKey(w,Key.Escape,ModifierKeys.None);
        Check(list.Items.Count==11&&filter.Text=="","Esc limpa colunas e texto");
        w.Width=810;w.Height=450;Wait(120);
        var menuButton=Field<Button>(w,"allFilters");
        Click(menuButton);var menu=Field<ContextMenu>(w,"activeFilters");
        var type=menu.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,"Tipo"));
        type.IsSubmenuOpen=true;Wait(120);
        Check(menu.IsOpen&&type.Items.OfType<MenuItem>().Any(m=>Equals(m.Header,".txt")),"coluna oculta via filtros");
        type.IsSubmenuOpen=false;
        Menu(menu.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,"Incluir subpastas")));
        menu.IsOpen=false;Ready(w);
        list.SelectAll();var paths=(string[])typeof(Files).GetMethod("Selected",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(w,null);
        Check(list.Items.Count==12&&paths.Length==11&&!paths.Any(x=>x.EndsWith("alvo-interno.txt")),"seleção recursiva sem duplicar filhos");
        list.UnselectAll();
        query("alvo-interno",1);
        Check(Field<bool>(w,"recursive")&&list.Items.Count==1,"resultado recursivo");
        filter.Focus();PressKey(w,Key.F5,ModifierKeys.None);Check(list.Items.Count==1,"F5 recursivo");
        PressKey(w,Key.Escape,ModifierKeys.None);
        Check(!Field<bool>(w,"recursive")&&list.Items.Count==11,"escopo normal restaurado");
        ReadGate.Reset();
        try{
            Call(w,"SetTree",true);Check(Field<bool>(w,"searchingTree"),"busca em andamento");
            Route(filter,Key.Escape);ReadGate.Set();Ready(w);
            Check(!Field<bool>(w,"recursive")&&list.Items.Count==11,"cancelar busca");
        }finally{ReadGate.Set();}
        query("*.txt",5);w.OpenHere(nested);Ready(w);
        Check(filter.Text==""&&list.Items.Count==1,"nova pasta sem filtros herdados");
        w.Close();
    }
 }
}
