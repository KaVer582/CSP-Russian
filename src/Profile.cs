// Словари содержат адреса полей, русские надписи и контрольные суммы. Оригиналы остаются у пользователя.
using System;
using System.Linq;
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
internal sealed class Field {
    public readonly ulong Key;
    public readonly string Hash;
    public Field(ulong id,string hash){Key=id;Hash=hash;}
}
internal sealed class Entry {
    public readonly List<Field> Corpus=new List<Field>();
    public int Relocated,Skipped;
    public string Name,En,Ru,Local,First;
    public int Count;
    public readonly HashSet<ulong> Unique=new HashSet<ulong>();
    public readonly Dictionary<string,ulong> Locations=new Dictionary<string,ulong>();
    public readonly Dictionary<ulong,string> English=new Dictionary<ulong,string>();
    public readonly Dictionary<ulong,string> Changes=new Dictionary<ulong,string>();
    public bool Modified {get{return Count>0;}}
}
internal sealed class Profile {
    public string Version,Release,ReferenceExe;
    public Profile Next,Legacy;
    public readonly List<Entry> Files=new List<Entry>();
    public int Count,Modified;
    internal static Profile Load() {
        using(var embed=typeof(Profile).Assembly.GetManifestResourceStream("CSP.RU"))
        using(var gz=new GZipStream(embed,CompressionMode.Decompress))
        using(var mem=new MemoryStream()){
            byte[] buf=new byte[32768]; int n;
            while((n=gz.Read(buf,0,buf.Length))>0){mem.Write(buf,0,n);Util.Require(mem.Length<16000000,"Ошибка размера пакета.");}
            byte[] payload=mem.ToArray();
            Util.Require(Util.Sha(payload)==Stamp.Hash,"Повреждён встроенный словарь. Получите исправную копию установщика.");
            string raw=Util.Utf.GetString(payload);
            const string err="Неверный набор словарей.";
            var blocks=raw.Split(new[]{"\nCSPRU3\t"},StringSplitOptions.None);
            Util.Require(blocks.Length>=3,err);
            Profile p=null,last=null;
            for(int i=0;i<blocks.Length;i++){
                string block=i==0?blocks[i]:"CSPRU3\t"+blocks[i];
                Profile part=Parse(block);
                if(i<2)part.Legacy=Parse(block,true);
                if(last==null)p=part;
                else {
                    Util.Require(new Version(part.Version)>new Version(last.Version)&&p.Release==part.Release&&
                        p.Files.Select(x=>x.Name).SequenceEqual(part.Files.Select(x=>x.Name)),err);
                    last.Next=part;
                }
                last=part;
            }
            Util.Require(p.Version=="5.0.0.0"&&p.Next.Version=="5.1.2.0",err);
            p.Legacy.Next=p.Next.Legacy;
            return p;
        }
    }
    static bool Digest(string s){return System.Text.RegularExpressions.Regex.IsMatch(s,"^[0-9a-f]{64}$");}
    internal static Profile Parse(string text,bool legacy=false){
        var p=new Profile(); var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sr=new StringReader(text);string[] header=sr.ReadLine().Split('\t');
        const string err="Неверная структура пакета перевода.";
        Util.Require(header.Length==6&&header[0]=="CSPRU3"&&Digest(header[3]),err);
        p.Version=header[1];p.Release=header[2];p.ReferenceExe=header[3];
        string line;Entry f=null;
        while((line=sr.ReadLine())!=null){
            string[] a=line.Split('\t');
            if(a[0]=="F"){
                Guid id;Util.Require(a.Length==8&&Guid.TryParseExact(a[1],"D",out id)&&seen.Add(a[1]),err);
                f=new Entry{Name=a[1],En=a[2],Ru=legacy?a[7]:a[3],Local=a[4],First=a[5],Count=int.Parse(a[6])};
                Util.Require(Digest(f.En)&&Digest(f.Ru)&&Digest(f.Local)&&Digest(f.First)&&f.Count>=0&&(f.En!=f.Ru)==f.Modified,err);
                p.Files.Add(f);if(f.Modified)p.Modified++;
            } else {
                bool label=a[0]=="T";
                Util.Require(f!=null&&(label?a.Length==7&&Digest(a[4])&&(a[5]=="U"||a[5]=="-"):a[0]=="H"&&a.Length==4&&Digest(a[3])),err);
                ulong key=((ulong)uint.Parse(a[1])<<32)|uint.Parse(a[2]);
                if(!legacy)f.Corpus.Add(new Field(key,label?a[4]:a[3]));
                if(!label)continue;
                string rus=Unescape(legacy&&a[6]!="-"?a[6]:a[3]);
                Util.Require(rus.Length>0&&rus.Length<20000&&rus.IndexOf('\0')<0,err);
                if(a[5]=="U")f.Unique.Add(key);
                f.English.Add(key,a[4]);f.Changes.Add(key,rus);p.Count++;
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
    Entry selected;
    const string Wrong="Формат языкового файла не распознан. Проверьте папку Paint и восстановите английский прежним установщиком, если перевод уже стоял.";
    Resource(byte[] b,Entry f){original=b;spec=f;}
    int U(int pos){
        Util.Require(pos>=0&&pos<=original.Length-4,Wrong);
        int v=(original[pos]<<24)|(original[pos+1]<<16)|(original[pos+2]<<8)|original[pos+3];
        Util.Require(v>=0,Wrong);return v;
    }
    void Put(int v){output.WriteByte((byte)(v>>24));output.WriteByte((byte)(v>>16));output.WriteByte((byte)(v>>8));output.WriteByte((byte)v);}
    void Table(int start,int end,int level,int group,int section) {
        int count=U(start);Util.Require(count<=100000&&level<=3,Wrong);
        if(level==0)Util.Require(count==3,Wrong);
        int pos=checked(start+4+12*count);
        Util.Require(pos<=end,Wrong);
        Put(count);long header=output.Position;output.SetLength(header+count*12);output.Position=output.Length;
        var seen=new HashSet<int>();
        for(int i=0;i<count;i++){
            int h=start+4+12*i,id=U(h),off=U(h+4),size=U(h+8);
            Util.Require(seen.Add(id)&&off==pos&&size>0&&size<=end-off,Wrong);
            if(level==0)Util.Require(id==i+1,Wrong);
            int next=off+size;int addr=(int)output.Position;
            if(level==0&&id==1) Table(off,next,1,0,0);
            else if(level==1) Table(off,next,2,id,0);
            else if(level==2) Table(off,next,3,group,id);
            else if(level==3&&section==1) {
                Util.Require(size>=4&&U(off)==size-4,Wrong);
                string text=Util.Utf.GetString(original,off+4,size-4);
                Util.Require(text.IndexOf('\0')<0&&text.IndexOf('\uFFFD')<0,Wrong);
                ulong key=((ulong)(uint)group<<32)|(uint)id;
                string ru;
                bool known=spec.Changes.TryGetValue(key,out ru);
                if(selected!=null && known && text==ru)
                    throw new InvalidDataException("В английских ресурсах уже есть русский перевод. Сначала восстановите оригиналы предыдущим установщиком.");
                string digest=(selected!=null||known)?Util.Sha(Util.Utf.GetBytes(text)):null;
                if(selected!=null&&spec.Changes.Count==0){
                    Util.Require(!System.Text.RegularExpressions.Regex.IsMatch(text,@"[А-Яа-яЁё]{3,}"),
                        "В английских файлах уже есть русский текст. Верните оригиналы прежним установщиком.");
                    Util.Require(selected.Corpus.Count<100000,Wrong);
                    selected.Corpus.Add(new Field(key,digest));
                }
                if(selected!=null&&spec.Unique.Count>0)
                    selected.Locations[digest]=selected.Locations.ContainsKey(digest)?ulong.MaxValue:key;
                if(known&&digest==spec.English[key]){
                    if(selected!=null){
                        selected.Changes.Add(key,ru);
                        selected.English.Add(key,spec.English[key]);
                    }
                    byte[] data=Util.Utf.GetBytes(ru);Put(data.Length);output.Write(data,0,data.Length);hits++;
                } else output.Write(original,off,size);
            } else output.Write(original,off,size);
            int after=(int)output.Position;output.Position=header+12*i;
            Put(id);Put(addr);Put(after-addr);output.Position=after;pos=next;
        }
        Util.Require(pos==end,Wrong);
    }
    // Derive an immutable set of replacements from this build's original file.
    internal static Entry Match(Entry reference,byte[] source){
        var file=new Entry{Name=reference.Name,En=Util.Sha(source)};
        var doc=new Resource(source,reference){selected=file};
        using(doc.output){
            try{doc.Table(0,source.Length,0,0,0);}
            catch(DecoderFallbackException){throw new InvalidDataException(Wrong);}
            file.Count=doc.hits;
            var bytes=doc.output.ToArray();
            Util.Require(bytes.Length<=16000000,Wrong);
            file.Ru=Util.Sha(bytes);
            Util.Require(file.Modified==(file.En!=file.Ru),Wrong);
            if(file.En==reference.En)Util.Require(file.Ru==reference.Ru&&file.Count==reference.Count,Wrong);
            return file;
        }
    }
    // Only migrate a unique phrase within its own group when another unique phrase
    // independently demonstrates the same shift. No fuzzy text matching.
    internal static void Expand(Entry reference,Entry file,byte[] source){
        var moves=new Dictionary<ulong,ulong>();
        foreach(ulong key in reference.Unique){
            ulong target;
            if(file.Locations.TryGetValue(reference.English[key],out target)&&target!=ulong.MaxValue&&
                (target>>32)==(key>>32)&&target!=key&&!file.Changes.ContainsKey(target))
                moves.Add(key,target);
        }
        foreach(var group in moves.GroupBy(m=>new {section=m.Key>>32,delta=(long)(uint)m.Value-(long)(uint)m.Key})){
            if(group.Count()<2)continue;
            foreach(var pair in group){
                file.English.Add(pair.Value,reference.English[pair.Key]);
                file.Changes.Add(pair.Value,reference.Changes[pair.Key]);
            }
        }
        if(file.Count==file.Changes.Count)return;
        file.Count=file.Changes.Count;
        var doc=new Resource(source,file);
        using(doc.output){
            doc.Table(0,source.Length,0,0,0);
            Util.Require(doc.hits==file.Count&&doc.output.Length<=16000000,Wrong);
            file.Ru=Util.Sha(doc.output.ToArray());
            Util.Require(file.Ru!=file.En,Wrong);
        }
    }
    internal static Entry Best(Entry first,Entry second,byte[] source){
        string hash=Util.Sha(source);
        if(first.En==hash)return Match(first,source);
        if(second.En==hash)return Match(second,source);
        var a=Match(first,source);
        var b=Match(second,source);
        Expand(first,a,source);
        Expand(second,b,source);
        return a.Count>=b.Count?a:b;
    }
    internal static Entry Resolve(Entry[] references,byte[] source){
        string hash=Util.Sha(source);
        foreach(var f in references)if(f.En==hash)return f;
        Util.Require(!references.Any(f=>f.Modified&&(hash==f.Ru||hash==f.Local||hash==f.First)),
            "В этой папке уже есть перевод. Верните английский прежним установщиком.");
        var file=Match(new Entry{Name=references[0].Name},source);
        Context.Select(references,file);
        // A handful of generic labels is not sufficient evidence for a large
        // module. Never rewrite a low-confidence optional resource.
        int minimum=Math.Max(3,references.Min(r=>r.Count)/4);
        if(file.Count<minimum)return new Entry{Name=file.Name,En=file.En,Ru=file.En,Skipped=file.Count+file.Skipped};
        var doc=new Resource(source,file);
        using(doc.output){
            doc.Table(0,source.Length,0,0,0);
            Util.Require(doc.hits==file.Count&&doc.output.Length<=16000000,Wrong);
            file.Ru=Util.Sha(doc.output.ToArray());
            Util.Require(file.Ru!=file.En,Wrong);
        }
        return file;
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