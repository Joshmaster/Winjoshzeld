using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
namespace Winjoshzeld {
 internal sealed partial class Files {
    [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int StrCmpLogicalW(string left,string right);
    sealed class Logical : IComparer<string>{
        public int Compare(string a,string b){return StrCmpLogicalW(a,b);}
    }
    static readonly Logical logical=new Logical();
    static string Fold(string s){
        var normalized=s.Normalize(NormalizationForm.FormD);
        var text=new StringBuilder(normalized.Length);
        foreach(char c in normalized)if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)
            text.Append(char.ToLowerInvariant(c));
        return text.ToString();
    }
    // No user-provided regex. Remember only the most recent wildcard.
    static bool Glob(string s,string pattern){
        int i=0,j=0,star=-1,retry=0;
        while(i<s.Length){
            if(j<pattern.Length&&pattern[j]=='*'){star=j++;retry=i;}
            else if(j<pattern.Length&&(pattern[j]=='?'||pattern[j]==s[i])){i++;j++;}
            else if(star>=0){j=star+1;i=++retry;}
            else return false;
        }
        while(j<pattern.Length&&pattern[j]=='*')j++;
        return j==pattern.Length;
    }
    static long SizeValue(string value){
        var m=Regex.Match(value.Trim(),@"^(\d+(?:[.,]\d+)?)\s*([kmgt]?)(?:i?b)?$");
        decimal n;
        if(!m.Success||!decimal.TryParse(m.Groups[1].Value.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n))throw new FormatException();
        string prefix=m.Groups[2].Value;
        int units=prefix==""?0:"kmgt".IndexOf(prefix)+1;
        while(units-->0)n*=1024;
        return (long)n;
    }
    static long DateValue(string value){
        value=value.Trim();
        if(value=="hoje"||value=="today")return DateTime.Today.Ticks;
        if(value=="ontem"||value=="yesterday")return DateTime.Today.AddDays(-1).Ticks;
        return DateTime.ParseExact(value,new[]{"yyyy-MM-dd","d/M/yyyy","dd/MM/yyyy"},CultureInfo.InvariantCulture,DateTimeStyles.None).Ticks;
    }
    static Func<Entry,bool> Range(string value,bool date){
        Func<string,long> read=date?(Func<string,long>)DateValue:SizeValue;
        var op=Regex.Match(value,@"^(>=|<=|>|<|=)").Value;
        string[] ends=value.Substring(op.Length).Split(new[]{".."},StringSplitOptions.None);
        if(ends.Length>2||ends.Length==2&&op!="")throw new FormatException();
        long a=read(ends[0]),b=ends.Length==1?a:read(ends[1]);
        if(b<a)throw new FormatException();
        return x=>{
            long n=date?x.Date.Date.Ticks:x.Bytes;
            if(date?x.Date==default(DateTime):n<0)return false;
            return op==">="?n>=a:op=="<="?n<=a:op==">"?n>a:op=="<"?n<a:n>=a&&n<=b;
        };
    }
    static Func<Entry,bool> Term(string input){
        int colon=input.IndexOf(':');
        string field=colon<0?"":Fold(input.Substring(0,colon));
        string s=Fold(input.Substring(colon+1).Trim('"'));
        if(s.Length==0)throw new FormatException();
        switch(field){
            case "size":case "tamanho":case "system.size":return Range(s,false);
            case "data":case "modificado":case "datemodified":case "system.datemodified":return Range(s,true);
            case "tipo":case "ext":case "type":case "kind":case "system.fileextension":case "system.kind":
                s=s.TrimStart('*','.');
                if(s=="")throw new FormatException();
                if(s=="pasta"||s=="folder"||s=="pastas")return x=>x.Folder;
                if(s=="arquivo"||s=="file")return x=>!x.Folder;
                if(s=="imagem"||s=="picture")return x=>!x.Folder&&"|JPG|JPEG|PNG|GIF|WEBP|BMP|TIFF|AVIF|HEIC|".Contains("|"+x.Kind+"|");
                return x=>!x.Folder&&String.Equals(x.Kind,s,StringComparison.OrdinalIgnoreCase);
            case "":case "nome":case "name":case "system.filename":
                if(s=="*.*")return x=>true;
                if(s.Contains("*")||s.Contains("?"))return x=>Glob(x.SearchName,s);
                return x=>x.SearchName.Contains(s);
            default:throw new FormatException();
        }
    }
    static Func<Entry,bool> ParseFilter(string text){
        string trimmed=text.Trim();
        if(trimmed=="")return x=>true;
        if(trimmed.Length>512||trimmed.Count(c=>c=='"')%2!=0)throw new FormatException();
        var alternatives=new List<List<Func<Entry,bool>>>();
        var terms=new List<Func<Entry,bool>>();alternatives.Add(terms);
        bool invert=false,need=false;
        foreach(Match match in Regex.Matches(trimmed,"(?:[^\\s\\\"]+|\\\"[^\\\"]*\\\")+")){
            string word=match.Value;
            if(word=="OR"||word=="OU"||word=="AND"||word=="E"){
                if(terms.Count==0||need||invert)throw new FormatException();
                if(word=="OR"||word=="OU"){terms=new List<Func<Entry,bool>>();alternatives.Add(terms);}
                need=true;continue;
            }
            if(word=="NOT"||word=="NÃO"){invert=!invert;need=true;continue;}
            var predicate=Term(word);
            if(invert)terms.Add(x=>!predicate(x));else terms.Add(predicate);
            need=invert=false;
        }
        if(need||terms.Count==0)throw new FormatException();
        return x=>alternatives.Any(group=>group.All(fn=>fn(x)));
    }
 }
}
