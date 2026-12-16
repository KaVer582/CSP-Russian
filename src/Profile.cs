// Список замен содержит только номера полей и русский текст. Исходные данные берутся у владельца программы.
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;

namespace CspRussian {
internal static class Util {
    internal static readonly UTF8Encoding Utf=new UTF8Encoding(false,true);
    internal static string Sha(byte[] b) { using(var h=SHA256.Create()) return Hex(h.ComputeHash(b)); }
    internal static string FileSha(string path) {
        using(var input=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var h=SHA256.Create()) return Hex(h.ComputeHash(input));
    }
    static string Hex(byte[] b) {return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
    internal static void Require(bool ok,string message) { if(!ok)throw new InvalidDataException(message); }
    internal static string Short(string s){return s.Length>8?s.Substring(0,8):s;}
}
internal sealed class Entry {
    public string Name,En,Ru,Local,First;
    public int Count;
    public readonly Dictionary<ulong,string> Changes=new Dictionary<ulong,string>();
    public bool Modified {get{return Count>0;}}
}
internal sealed class Profile {
    public string Version,Release,ReferenceExe;
    public readonly List<Entry> Files=new List<Entry>();
    public int Count,Modified;
    internal static Profile Load() {
        using(var embed=typeof(Profile).Assembly.GetManifestResourceStream("CSP.RU"))
        using(var gz=new GZipStream(embed,CompressionMode.Decompress))
        using(var mem=new MemoryStream()){
            byte[] buf=new byte[32768]; int n;
            while((n=gz.Read(buf,0,buf.Length))>0){mem.Write(buf,0,n);Util.Require(mem.Length<8000000,"Ошибка размера пакета.");}
            byte[] payload=mem.ToArray();
            Util.Require(Util.Sha(payload)==Stamp.Hash,"Повреждён встроенный словарь. Получите исправную копию установщика.");
            return Parse(Util.Utf.GetString(payload));
        }
    }
    static bool Digest(string s){return System.Text.RegularExpressions.Regex.IsMatch(s,"^[0-9a-f]{64}$");}
    internal static Profile Parse(string text){
        var p=new Profile(); var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sr=new StringReader(text);string[] header=sr.ReadLine().Split('\t');
        const string err="Неверная структура пакета перевода.";
        Util.Require(header.Length==6&&header[0]=="CSPRU1"&&Digest(header[3]),err);
        p.Version=header[1];p.Release=header[2];p.ReferenceExe=header[3];
        string line;Entry f=null;
        while((line=sr.ReadLine())!=null){
            string[] a=line.Split('\t');
            if(a[0]=="F"){
                Guid id;Util.Require(a.Length==7&&Guid.TryParseExact(a[1],"D",out id)&&seen.Add(a[1]),err);
                f=new Entry{Name=a[1],En=a[2],Ru=a[3],Local=a[4],First=a[5],Count=int.Parse(a[6])};
                Util.Require(Digest(f.En)&&Digest(f.Ru)&&Digest(f.Local)&&Digest(f.First)&&f.Count>=0&&(f.En!=f.Ru)==f.Modified,err);
                p.Files.Add(f);if(f.Modified)p.Modified++;
            } else {
                Util.Require(f!=null&&a.Length==4&&a[0]=="T",err);
                ulong key=((ulong)uint.Parse(a[1])<<32)|uint.Parse(a[2]);
                string rus=Unescape(a[3]);
                Util.Require(rus.Length>0&&rus.Length<20000&&rus.IndexOf('\0')<0,err);
                f.Changes.Add(key,rus);p.Count++;
            }
        }
        foreach(var file in p.Files)Util.Require(file.Count==file.Changes.Count,err);
        Util.Require(p.Files.Count==int.Parse(header[4])&&p.Count==int.Parse(header[5])&&p.Modified>0,err);
        return p;
    }
    static string Unescape(string s){
        var b=new StringBuilder(s.Length);
        for(int i=0;i<s.Length;i++){
            if(s[i]!='\\'){b.Append(s[i]);continue;}
            char c=s[++i];
            switch(c){case 'r':b.Append('\r');break;case 'n':b.Append('\n');break;
                case 't':b.Append('\t');break;case '\\':b.Append('\\');break;
                default:throw new InvalidDataException("Ошибка кодировки словаря.");}
        }
        return b.ToString();
    }
}
// Повторяет структуру индексов из resource.cjs. Каждый уровень хранит абсолютные адреса и байтовые длины.
internal sealed class Resource {
    readonly byte[] original;
    readonly Entry spec;
    readonly MemoryStream output=new MemoryStream();
    int hits;
    const string Wrong="Языковой файл имеет неизвестный формат. Установка остановлена.";
    Resource(byte[] b,Entry f){original=b;spec=f;}
    int U(int pos){
        Util.Require(pos>=0&&pos<=original.Length-4,Wrong);
        int v=(original[pos]<<24)|(original[pos+1]<<16)|(original[pos+2]<<8)|original[pos+3];
        Util.Require(v>=0,Wrong);return v;
    }
    void Put(int v){output.WriteByte((byte)(v>>24));output.WriteByte((byte)(v>>16));output.WriteByte((byte)(v>>8));output.WriteByte((byte)v);}
    void Table(int start,int end,int level,int group,int section) {
        int count=U(start);Util.Require(count<=100000&&level<=3,Wrong);
        int pos=checked(start+4+12*count);
        Util.Require(pos<=end,Wrong);
        Put(count);long header=output.Position;output.SetLength(header+count*12);output.Position=output.Length;
        var seen=new HashSet<int>();
        for(int i=0;i<count;i++){
            int h=start+4+12*i,id=U(h),off=U(h+4),size=U(h+8);
            Util.Require(seen.Add(id)&&off==pos&&size>0&&size<=end-off,Wrong);
            int next=off+size;int addr=(int)output.Position;
            if(level==0&&id==1) Table(off,next,1,0,0);
            else if(level==1) Table(off,next,2,id,0);
            else if(level==2) Table(off,next,3,group,id);
            else if(level==3&&section==1) {
                Util.Require(size>=4&&U(off)==size-4,Wrong);
                string ru;
                if(spec.Changes.TryGetValue(((ulong)(uint)group<<32)|(uint)id,out ru)){
                    byte[] data=Util.Utf.GetBytes(ru);Put(data.Length);output.Write(data,0,data.Length);hits++;
                } else output.Write(original,off,size);
            } else output.Write(original,off,size);
            int after=(int)output.Position;output.Position=header+12*i;
            Put(id);Put(addr);Put(after-addr);output.Position=after;pos=next;
        }
        Util.Require(pos==end,Wrong);
    }
    internal static byte[] Make(Entry f,byte[] source){
        Util.Require(Util.Sha(source)==f.En,"Исходный файл изменился. Обновите проверку.");
        var doc=new Resource(source,f);
        using(doc.output) {
            doc.Table(0,source.Length,0,0,0);
            var b=doc.output.ToArray();
            Util.Require(doc.hits==f.Count&&Util.Sha(b)==f.Ru,"Не удалось проверить результат перевода файла "+Util.Short(f.Name)+".");
            return b;
        }
    }
}
}
