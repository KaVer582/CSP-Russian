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
    public bool CanChange {get{return Action==Mode.Install||Action==Mode.Remove||Action==Mode.Recover;}}
}
internal static class Detect {
#if TEST
    internal static string TestBase;
    internal static bool TestRunning;
#endif
    public const string Paint="CLIPStudioPaint.exe";
    static readonly string[] Parts={"",@"CLIP STUDIO PAINT",@"CLIP STUDIO 1.5\CLIP STUDIO PAINT",@"CELSYS\CLIP STUDIO 1.5\CLIP STUDIO PAINT",@"CELSYS\CLIP STUDIO PAINT"};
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
            Add(paths,Path.Combine(d.Name,"Program Files")); Add(paths,Path.Combine(d.Name,"CELSYS"));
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
    static string BackupName(string root,Profile p) {
#if TEST
        string parent=TestBase;
#else
        string drive=Path.GetPathRoot(root);
        string parent=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if(!string.Equals(drive,Path.GetPathRoot(parent),StringComparison.OrdinalIgnoreCase))parent=drive;
#endif
        string key=Util.Sha(Util.Utf.GetBytes(root.ToUpperInvariant())).Substring(0,20);
        return Path.Combine(parent,"CSP Russian Backups",p.Version+"-"+key);
    }
    static string VerifyVersion(string exe,Profile p,Finding s){
        SafePath.Plain(exe,false);
        var v=FileVersionInfo.GetVersionInfo(exe);
        s.Version=string.Format("{0}.{1}.{2}.{3}",v.FileMajorPart,v.FileMinorPart,v.FileBuildPart,v.FilePrivatePart);
        Util.Require(s.Version==p.Version,"Этот пакет подходит только для Clip Studio Paint 5.0.0. Версия не совпадает.");
        Util.Require(string.Equals(v.OriginalFilename,Paint,StringComparison.OrdinalIgnoreCase)
            &&string.Equals(v.ProductName,"CLIP STUDIO PAINT",StringComparison.OrdinalIgnoreCase)
            &&(v.CompanyName??"").IndexOf("CELSYS",StringComparison.OrdinalIgnoreCase)>=0,
            "Не удалось подтвердить, что это Clip Studio Paint. Выберите другую папку.");
        return Util.FileSha(exe);
    }
    internal static Finding Scan(string root,Profile p){
        var s=new Finding{Folder=root,Version="—"};
        try{
            if(string.IsNullOrEmpty(root)){s.Detail="Clip Studio Paint не найдена. Выберите папку, где лежит CLIPStudioPaint.exe.";return s;}
            root=SafePath.Normal(root);s.Folder=root;SafePath.Tree(root);
            string exe=Path.Combine(root,Paint);
            Util.Require(File.Exists(exe),"В этой папке нет CLIPStudioPaint.exe. Выберите папку программы.");
            s.ExeHash=VerifyVersion(exe,p,s);
            s.Backup=BackupName(root,p);
            s.Target=Path.Combine(root,@"resource\english");
            Util.Require(Directory.Exists(s.Target),"Не найдены английские ресурсы Paint. Установка недоступна.");
            SafePath.Tree(s.Target);
            string[] contents=Directory.GetFileSystemEntries(s.Target);
            Util.Require(contents.Length==p.Files.Count,"Набор языковых файлов отличается от поддерживаемого. Замена запрещена.");
            var exact=new HashSet<string>(contents.Select(path=>Path.GetFileName(path)),StringComparer.OrdinalIgnoreCase);
            int en=0,ru=0,local=0,first=0;
            var stamp=new StringBuilder();
            foreach(var f in p.Files){
                string dest=Path.Combine(s.Target,f.Name);
                Util.Require(exact.Contains(f.Name),"В папке языковых ресурсов не хватает файла "+Util.Short(f.Name)+".");
                SafePath.Plain(dest,false);
                Util.Require(new FileInfo(dest).Length<=16000000,"Неожиданный размер ресурса "+Util.Short(f.Name)+".");
                string h=Util.FileSha(dest);stamp.Append(h);
                if(!f.Modified){Util.Require(h==f.En,"Изменён служебный ресурс "+Util.Short(f.Name)+". Установка запрещена.");continue;}
                Util.Require(h==f.En||h==f.Ru||h==f.Local||h==f.First,"Неизвестный языковой ресурс "+Util.Short(f.Name)+". Нельзя безопасно заменить файлы.");
                if(f.En==h)en++;if(f.Ru==h)ru++;if(f.Local==h)local++;if(f.First==h)first++;
            }
            s.Stamp=Util.Sha(Util.Utf.GetBytes(stamp.ToString()));s.Translated=ru;
            if(local==p.Modified||first==p.Modified){
                s.Action=Mode.Legacy;
                s.Detail="Установлена локальная версия "+(local==p.Modified?"1.1":"1.0")+". Повторная установка не нужна. Для возврата к английскому используйте «3 Вернуть английский.cmd» из прежнего пакета.";
                return s;
            }
            Util.Require(en+ru==p.Modified,"Ресурсы относятся к разным редакциям перевода. Используйте копии из прежнего пакета.");
            if(en==p.Modified){
                Store.Backups(s,p,false);
                s.Detail="Версия 5.0.0 и все "+p.Files.Count+" ресурсов совместимы. Можно установить русский перевод.";
                s.Action=Mode.Install;
            }else{
                Store.Backups(s,p,true);
                s.Action=ru==p.Modified?Mode.Remove:Mode.Recover;
                s.Detail=s.Action==Mode.Remove?"Русский перевод уже установлен. Оригиналы проверены. Можно вернуть английский интерфейс.":
                  "Обнаружена незавершённая операция. Оригиналы проверены. Сначала восстановите английский интерфейс.";
            }
        } catch(Exception e){s.Action=Mode.Blocked;s.Detail=Message(e);}
        return s;
    }
    internal static string Message(Exception ex){
        if(ex is InvalidDataException||ex is InvalidOperationException)return ex.Message;
        if(ex is UnauthorizedAccessException||ex is System.Security.SecurityException)return "Нет доступа к файлам. Проверьте права на выбранную папку.";
        if(ex is DirectoryNotFoundException||ex is FileNotFoundException)return "Не найден файл или каталог. Проверьте папку программы и резервные копии.";
        if(ex is IOException)return "Не удалось прочитать или записать файл. Проверьте свободное место и закройте программы, которые используют эти файлы.";
        return "Не удалось выполнить операцию. Проверьте папку программы и повторите проверку.";
    }
    internal static Finding Auto(Profile p){
        var list=Candidates();Finding first=null;
        foreach(var dir in list){Finding s=Scan(dir,p);if(s.CanChange||s.Action==Mode.Legacy)return s;if(first==null)first=s;}
        return first??Scan(null,p);
    }
}
}
