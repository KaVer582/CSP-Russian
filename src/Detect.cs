using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Principal;
using System.Linq;
using Microsoft.Win32;

namespace CspRussian {
internal static class SafePath {
    internal static string Normal(string dir) {
        Util.Require(!string.IsNullOrWhiteSpace(dir)&&System.Text.RegularExpressions.Regex.IsMatch(dir,@"^[A-Za-z]:[\\/]")&&dir.LastIndexOf(':')==1,"Укажите папку на локальном диске.");
        string path=Path.GetFullPath(dir).TrimEnd('\\');
        Util.Require(path.Length>3&&path.Length<185,"Выберите локальную папку Paint с более коротким путём.");
        DriveInfo drive=new DriveInfo(Path.GetPathRoot(path));
        Util.Require(drive.DriveType==DriveType.Fixed&&drive.DriveFormat=="NTFS","Поддерживаются локальные диски NTFS.");
        return path;
    }
    internal static void Plain(string path,bool directory) {
        var attr=File.GetAttributes(path);
        Util.Require((attr&FileAttributes.ReparsePoint)==0&&((attr&FileAttributes.Directory)!=0)==directory,"Обнаружена ссылка или перенаправление. Выберите папку самой программы.");
    }
    internal static void Tree(string path){
        for(var d=new DirectoryInfo(path);d!=null;d=d.Parent) Plain(d.FullName,true);
    }
    internal static byte[] Verified(string path,string hash){
        Plain(path,false);
        Util.Require(new FileInfo(path).Length<=16000000,"Неожиданный размер ресурса.");
        byte[] b=File.ReadAllBytes(path);
        Util.Require(Util.Sha(b)==hash,"Контрольная сумма файла "+Util.Short(Path.GetFileName(path))+" не совпадает. Запись остановлена.");
        return b;
    }
}
internal enum Mode {Install,Remove,Recover,Legacy,Blocked}
internal sealed class Finding {
    public string Folder,Version,Detail,Backup,Target,ExeHash,Stamp;
    public Mode Action=Mode.Blocked;
    public int Translated;
    public Profile Plan;
    public string Seal;
    public string Inspecting;
    public int ResourceCount=-1;
    public List<string> Choices,Active;
    public int Previous,Relocated,Skipped;
    public bool ExactSet;
    public string Total {get{return Plan.Count.ToString("N0",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"));}}
    public string Relative {get{return Target==null||Folder==null?"—":Target.Substring(Folder.Length+1);}}
    public string Report(Profile dictionary){
        var b=new StringBuilder("CSP Russian "+dictionary.Release+"\r\nClip Studio Paint "+(Version??"—"));
        if(ResourceCount>=0)b.Append("\r\nОбъектов в папке английских ресурсов — ").Append(ResourceCount);
        if(Adaptive)b.Append("\r\nСовпадений — ").Append(Plan.Count)
            .Append(". Файлов с совпадениями — ").Append(Plan.Modified);
        if(Target!=null)b.Append("\r\nПапка ресурсов — ").Append(Relative);
        if(Previous>0)b.Append("\r\nРаспознан прежний перевод.");
        if(Adaptive&&!ExactSet)b.Append("\r\nПеренесено по контексту — ").Append(Relocated).Append(". Пропущено при проверке контекста — ").Append(Skipped);
        if(Inspecting!=null)b.Append("\r\nПроверка остановилась на ресурсе ").Append(Util.Short(Inspecting));
        return b.Append("\r\n").Append(Detail).ToString();
    }
    public bool Adaptive {get{return Plan!=null;}}
    public string DisplayVersion {get{return Version!=null&&Version.EndsWith(".0")?Version.Substring(0,Version.Length-2):Version;}}
    public bool CanChange {get{return (Action==Mode.Install&&Previous==0)||Action==Mode.Remove||Action==Mode.Recover;}}
}
internal static class Detect {
#if TEST
    internal static string TestBase;
    internal static bool TestRunning;
#endif
    public const string Paint="CLIPStudioPaint.exe";
    static readonly string[] Parts={"",@"CLIP STUDIO PAINT",@"CLIP STUDIO 1.5\CLIP STUDIO PAINT",@"CELSYS\CLIP STUDIO 1.5\CLIP STUDIO PAINT",@"CELSYS\CLIP STUDIO PAINT",@"CLIP STUDIO\CLIP STUDIO PAINT",@"CELSYS\CLIP STUDIO\CLIP STUDIO PAINT",@"bin",@"x64"};
    static void Add(List<string> paths,string candidate) {
        if(string.IsNullOrEmpty(candidate)) return;
        try{
            string s=candidate.Trim().Trim('"');
            int i=s.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
            if(i>=0)s=Path.GetDirectoryName(s.Substring(0,i+4));
            if(!System.Text.RegularExpressions.Regex.IsMatch(s,@"^[a-zA-Z]:[\\/]"))return;
            foreach(string extra in Parts){
                string root=Path.GetFullPath(Path.Combine(s,extra)).TrimEnd('\\');
                if(!paths.Contains(root,StringComparer.OrdinalIgnoreCase)&&File.Exists(Path.Combine(root,Paint)))paths.Add(root);
            }
        }catch(IOException){}catch(ArgumentException){}catch(NotSupportedException){}catch(UnauthorizedAccessException){}
    }
    internal static string FromFolder(string dir){
        var l=new List<string>(); Add(l,dir);return l.Count==1?l[0]:dir;
    }
    internal static List<string> Candidates(){
        var paths=new List<string>();
        Add(paths,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        Add(paths,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        Add(paths,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs"));
        foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
            try{
                using(var root=RegistryKey.OpenBaseKey(hive,view)){
                    using(var key=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\"+Paint)){
                        if(key!=null)Add(paths,key.GetValue("") as string);
                    }
                    using(var reg=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")){
                        if(reg==null) continue;
                        foreach(var leaf in reg.GetSubKeyNames()){
                            try{using(var app=reg.OpenSubKey(leaf)){
                                if(app==null)continue;
                                string title=app.GetValue("DisplayName","") as string;
                                if(title==null||title.IndexOf("CLIP STUDIO PAINT",StringComparison.OrdinalIgnoreCase)<0) continue;
                                Add(paths,app.GetValue("DisplayIcon") as string); Add(paths,app.GetValue("InstallLocation") as string);
                            }}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
                        }
                    }
                }
            }catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(IOException){}
        }
        foreach(var d in DriveInfo.GetDrives()){
            if(d.DriveType!=DriveType.Fixed)continue;
            Add(paths,Path.Combine(d.Name,"CLIP STUDIO PAINT"));Add(paths,Path.Combine(d.Name,"Program Files")); Add(paths,Path.Combine(d.Name,"CELSYS"));
        }
        return paths;
    }
    internal static bool Admin(){
#if TEST
        return true;
#else
        using(var user=WindowsIdentity.GetCurrent())
            return new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator);
#endif
    }
    internal static bool Running(){
#if TEST
        return TestRunning;
#else
        foreach(string name in new[]{"CLIPStudioPaint","CLIPStudio"}){
            var procs=Process.GetProcessesByName(name);
            foreach(var proc in procs)proc.Dispose();
            if(procs.Length!=0)return true;
        }
        return false;
#endif
    }
    static string BackupName(string root,string version) {
#if TEST
        string parent=TestBase;
#else
        string drive=Path.GetPathRoot(root);
        string parent=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if(!string.Equals(drive,Path.GetPathRoot(parent),StringComparison.OrdinalIgnoreCase))parent=drive;
#endif
        string key=Util.Sha(Util.Utf.GetBytes(root.ToUpperInvariant())).Substring(0,20);
        return Path.Combine(parent,"CSP Russian Backups",version+"-"+key);
    }
    internal static bool Identity(FileVersionInfo v){
        return string.Equals(v.OriginalFilename,Paint,StringComparison.OrdinalIgnoreCase)
            &&string.Equals(v.ProductName,"CLIP STUDIO PAINT",StringComparison.OrdinalIgnoreCase)
            &&(v.CompanyName??"").IndexOf("CELSYS",StringComparison.OrdinalIgnoreCase)>=0;
    }
    static string VerifyVersion(string exe,Profile p,Finding s){
        SafePath.Plain(exe,false);
        var v=FileVersionInfo.GetVersionInfo(exe);
        s.Version=string.Format("{0}.{1}.{2}.{3}",v.FileMajorPart,v.FileMinorPart,v.FileBuildPart,v.FilePrivatePart);
        Util.Require(new Version(s.Version)>=new Version(p.Version),"Нужна Clip Studio Paint 5.0.0 или новее. Более ранние версии не поддерживаются.");
        Util.Require(Identity(v),
            "Не удалось подтвердить, что это Clip Studio Paint. Выберите другую папку.");
        return Util.FileSha(exe);
    }
    internal static Finding Scan(string root,Profile p){
        var s=new Finding{Folder=root,Version="—"};
        try{
            if(string.IsNullOrEmpty(root)){s.Detail="Не удалось найти Paint. Откройте редактор и нажмите «Найти на дисках» или выберите папку с CLIPStudioPaint.exe.";return s;}
            root=SafePath.Normal(root);s.Folder=root;SafePath.Tree(root);
            string exe=Path.Combine(root,Paint);
            Util.Require(File.Exists(exe),"В этой папке нет CLIPStudioPaint.exe. Выберите папку программы.");
            s.ExeHash=VerifyVersion(exe,p,s);
            s.Backup=BackupName(root,s.Version);
            s.Target=Layout.Find(root,p);
            string[] contents=Directory.GetFileSystemEntries(s.Target);s.ResourceCount=contents.Length;
            var exact=new HashSet<string>(contents.Select(path=>Path.GetFileName(path)),StringComparer.OrdinalIgnoreCase);
            Store.CheckDirectories(s);
            bool sealedPlan=File.Exists(Path.Combine(s.Backup,"CSP-Russian-1.2.sha256"));
            // Use the historical strict path only for the menu editions it
            // understands. Other builds with the same version use the same
            // structural and contextual checks as newer 5.x installations.
            if(s.Version!=p.Version||!Layout.Default(s)||sealedPlan||DifferentMenu(s,p)){
                Compatible(s,p,contents,sealedPlan);
                return s;
            }
            foreach(string extra in exact.Except(p.Files.Select(f=>f.Name),StringComparer.OrdinalIgnoreCase)){
                Guid ignored;
                Util.Require(Guid.TryParseExact(extra,"D",out ignored)||extra.Equals("desktop.ini",StringComparison.OrdinalIgnoreCase)||
                    extra.Equals("Thumbs.db",StringComparison.OrdinalIgnoreCase),
                    "В папке 5.0.0 найдены посторонние файлы. Проверьте, нет ли незавершённой установки языка.");
            }
            int en=0,ru=0,local=0,first=0,prior=0,unknown=0;
            var stamp=new StringBuilder();
            foreach(var f in p.Files){
                string dest=Path.Combine(s.Target,f.Name);
                Util.Require(exact.Contains(f.Name),"В папке языковых ресурсов не хватает файла "+Util.Short(f.Name)+".");
                SafePath.Plain(dest,false);
                Util.Require(new FileInfo(dest).Length<=16000000,"Неожиданный размер ресурса "+Util.Short(f.Name)+".");
                string h=Util.FileSha(dest);stamp.Append(h);
                if(!f.Modified){
                    bool known=false;
                    for(Profile variant=p;variant!=null;variant=variant.Next)
                        if(variant.Files.Any(x=>x.Name==f.Name&&x.En==h)){known=true;break;}
                    Util.Require(known,"Изменён служебный ресурс "+Util.Short(f.Name)+". Проверьте оригиналы этой установки Paint.");
                    continue;
                }
                string old=p.Legacy.Files.First(x=>x.Name==f.Name).Ru;
                if(old==h)prior++;
                if(h!=f.En&&h!=f.Ru&&h!=f.Local&&h!=f.First&&h!=old)unknown++;
                if(f.En==h)en++;if(f.Ru==h)ru++;if(f.Local==h)local++;if(f.First==h)first++;
            }
            s.Stamp=Util.Sha(Util.Utf.GetBytes(stamp.ToString()));s.Translated=ru;
            if(local==p.Modified||first==p.Modified){
                s.Action=Mode.Legacy;
                s.Detail="Установлена локальная версия "+(local==p.Modified?"1.1":"1.0")+". Повторная установка не нужна. Для возврата к английскому используйте «3 Вернуть английский.cmd» из прежнего пакета.";
                return s;
            }
            if(unknown!=0){
                Util.Require(en+unknown==p.Modified,"Есть следы прежнего перевода. Верните английский прежним установщиком.");
                Compatible(s,p,contents,false);
                return s;
            }
            if(en+ru!=p.Modified&&en+prior==p.Modified){
                s.Previous=3;ru=prior;s.Translated=prior;
            }
            Util.Require(en+ru==p.Modified,"Ресурсы относятся к разным редакциям перевода. Используйте копии из прежнего пакета.");
            if(en==p.Modified){
                Store.Backups(s,p,false);
                s.Detail="Версия 5.0.0 и все "+p.Files.Count+" ресурсов совместимы. Можно установить русский перевод.";
                s.Action=Mode.Install;
            }else{
                Store.Backups(s,p,true);
                s.Action=ru==p.Modified?Mode.Remove:Mode.Recover;
                s.Detail=s.Action==Mode.Remove?(s.Previous==0?"Русский перевод установлен. Оригиналы проверены. Можно вернуть английский интерфейс.":"Найден прежний перевод. Сначала верните английский, затем мастер предложит новый перевод."):
                  "Обнаружена незавершённая операция. Оригиналы проверены. Сначала восстановите английский интерфейс.";
            }
        } catch(Exception e){s.Action=Mode.Blocked;s.Detail=Message(e);}
        return s;
    }
    static bool DifferentMenu(Finding s,Profile p){
        var menu=p.Files.Single(x=>x.Name.StartsWith("742DEA58",StringComparison.OrdinalIgnoreCase));
        var path=Path.Combine(s.Target,menu.Name);
        SafePath.Plain(path,false);
        Util.Require(new FileInfo(path).Length<=16000000,"Слишком большой файл меню Paint.");
        string hash=Util.FileSha(path);
        return hash!=menu.En&&hash!=menu.Ru&&hash!=menu.Local&&hash!=menu.First&&
            hash!=p.Legacy.Files.Single(x=>x.Name==menu.Name).Ru;
    }
    static void Compatible(Finding s,Profile p,string[] contents,bool sealedPlan){
        if(!sealedPlan){
            Util.Require(!p.Files.Any(f=>File.Exists(Path.Combine(s.Backup,f.Name))),
                "Найдены копии от другой установки без подходящей контрольной суммы. Проверьте исходную папку Paint и версию перевода.");
        }
        try{AdaptiveScan(s,p,contents,0);}
        catch(InvalidDataException ex){
            // A previous adaptive release is eligible only with its original
            // verified manifest, at the original standard location.
            if(!sealedPlan||!Layout.Default(s)||s.Version==p.Version)throw;
            foreach(int old in new[]{2,1}){
                try{
                    AdaptiveScan(s,p.Legacy,contents,old);
                    if(s.Action==Mode.Install)s.Detail="Завершите прерванную операцию предыдущим мастером. Сохраните резервные копии.";
                    return;
                }catch(InvalidDataException){}
            }
            s.Plan=null;s.Previous=0;s.Inspecting=null;
            throw new InvalidDataException(ex.Message);
        }
    }
    static void AdaptiveScan(Finding s,Profile dictionary,string[] contents,int previous){
        s.Plan=null;s.ExactSet=false;s.Previous=previous;s.Skipped=0;s.Relocated=0;s.Action=Mode.Blocked;
        // Record only filenames from the bundled allowlist. Extra resources never enter a write operation.
        var names=new HashSet<string>(contents.Select(Path.GetFileName),StringComparer.OrdinalIgnoreCase);
        var plan=new Profile{Version=s.Version,Release=dictionary.Release};
        Store.CheckDirectories(s);
        int translated=0,anchors=0;
        var state=new StringBuilder();
        var hashes=new StringBuilder("CSPRU2\n"+s.Version+"\n"+s.Folder.ToUpperInvariant()+"\n");
        if(!Layout.Default(s))hashes.Append(s.Relative.ToUpperInvariant()).Append('\n');
        long bytes=0;
        bool newer=new Version(s.Version)>=new Version(dictionary.Next.Version);
        var primary=newer?dictionary.Next:dictionary;
        var secondary=newer?dictionary:dictionary.Next;
        var catalog=new List<Profile>();
        for(var item=dictionary;item!=null;item=item.Next)catalog.Add(item);
        if(previous==1)primary=dictionary;
        foreach(var reference in primary.Files){
            var other=secondary.Files.First(x=>x.Name==reference.Name);
            if(!reference.Modified&&!other.Modified)continue;
            s.Inspecting=reference.Name;
            var path=Path.Combine(s.Target,reference.Name);
            var copy=Path.Combine(s.Backup,reference.Name);
            bool saved=File.Exists(copy);
            if(!names.Contains(reference.Name)){
                Util.Require(!saved,"Отсутствует ранее изменённый языковой файл. Восстановление остановлено.");
                continue;
            }
            SafePath.Plain(path,false);
            var source=saved?copy:path;
            SafePath.Plain(source,false);
            bytes+=new FileInfo(source).Length;
            Util.Require(bytes<=64000000&&new FileInfo(source).Length<=16000000&&new FileInfo(path).Length<=16000000,
              "Превышен допустимый размер языковых данных.");
            var data=File.ReadAllBytes(source);
            var variants=catalog.Select(c=>c.Files.First(x=>x.Name==reference.Name)).ToArray();
            var file=previous==1?Resource.Match(reference,data):
                previous==2?Resource.Best(reference,other,data):Resource.Resolve(variants,data);
            s.Relocated+=file.Relocated;s.Skipped+=file.Skipped;
            var h=saved?Util.FileSha(path):file.En;
            Util.Require(h==file.En||h==file.Ru,"Ресурс "+Util.Short(file.Name)+" изменён после установки. Проверьте копии и версию Paint.");
            state.Append(reference.Name).Append(h);
            if(!file.Modified){
                Util.Require(!saved,"Резервная копия не соответствует словарю.");
                continue;
            }
            if(file.Name.StartsWith("742D",StringComparison.OrdinalIgnoreCase)){
                var anchorIds=new uint[]{320,324,331,334,340,343,350,358};
                var anchorHashes=new HashSet<string>(anchorIds.Select(id=>variants[0].English[(13UL<<32)|id]));
                anchors=file.English.Where(x=>anchorHashes.Contains(x.Value)).GroupBy(x=>x.Key>>32)
                    .Select(g=>g.Select(x=>x.Value).Distinct().Count()).DefaultIfEmpty(0).Max();
            }
            if(h==file.Ru)translated++;
            plan.Files.Add(file);plan.Modified++;plan.Count+=file.Count;
            hashes.Append(file.Name).Append(file.En).Append(file.Ru).Append('\n');
        }
        s.Inspecting=null;
        Util.Require(anchors>=3&&plan.Count>=100,"Не удалось опознать английское меню Paint. Проверьте язык и структуру ресурсов. Файлы не изменены.");
        s.Seal=Util.Sha(Util.Utf.GetBytes(hashes.ToString()));
        s.Stamp=Util.Sha(Util.Utf.GetBytes(state.ToString()+s.Seal));
        s.Plan=plan;s.Translated=translated;
        s.ExactSet=catalog.Any(v=>v.Count==plan.Count&&v.Modified==plan.Modified&&
            plan.Files.All(ch=>v.Files.Any(f=>f.Name==ch.Name&&f.En==ch.En&&f.Ru==ch.Ru)));
        Store.Backups(s,plan,translated!=0);
        Store.CheckSeal(s,translated!=0);
        if(translated==0){
            s.Action=Mode.Install;
            s.Detail=(s.ExactSet?"Ресурсы проверены. ":"Адаптивный перевод. ")+"Совпадений — "+s.Total+". Файлов для перевода — "+plan.Modified+
                (s.ExactSet?". Оригиналы сохранятся перед установкой.":". Неопознанные строки останутся на английском.");
        }else{
            s.Action=translated==plan.Modified?Mode.Remove:Mode.Recover;
            s.Detail=previous>0?"Распознан перевод 1.2 beta "+previous+". Копии проверены. Верните английский, затем мастер предложит новую версию.":(s.Action==Mode.Remove?"Перевод установлен. ":"Обнаружена незавершённая операция. ")+
              "Копии проверены. Можно вернуть английский интерфейс версии "+s.DisplayVersion+".";
        }
    }
    internal static string Message(Exception ex){
        if(ex is InvalidDataException||ex is InvalidOperationException)return ex.Message;
        if(ex is UnauthorizedAccessException||ex is System.Security.SecurityException)return "Нет доступа к файлам. Проверьте права на выбранную папку.";
        if(ex is DirectoryNotFoundException||ex is FileNotFoundException)return "Не найден файл или каталог. Проверьте папку программы и резервные копии.";
        if(ex is IOException)return "Не удалось прочитать или записать файл. Проверьте свободное место и закройте программы, которые используют эти файлы.";
        return "Не удалось выполнить операцию. Проверьте папку программы и повторите проверку.";
    }
    internal static Finding Auto(Profile p){
        return Locate(p,false,delegate{return false;});
    }
    internal static Finding Locate(Profile p,bool extended,Func<bool> cancel){
        var active=Layout.Active();
        var apps=Candidates();
        if(extended||(active.Count==0&&apps.Count==0))Discovery.Search(apps,Discovery.Roots(),cancel);
        if(cancel())return new Finding();
        return Layout.Choose(p,apps,active);
    }
}
}