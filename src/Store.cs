using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace CspRussian {
internal static class Store {
    static string CopyName(Finding s,Entry file){return Path.Combine(s.Backup,file.Name);}
#if TEST
    // Exercise the same protected ACL and access checks with the stand owner's SID.
    static SecurityIdentifier Admins=WindowsIdentity.GetCurrent().User;
#else
    static SecurityIdentifier Admins=new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null);
#endif
    static SecurityIdentifier SystemSid=new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null);
    static SecurityIdentifier Users=new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid,null);
    static void Folder(string path,bool create) {
        if(!Directory.Exists(path)&&create){
            SafePath.Tree(Path.GetDirectoryName(path));
            var sec=new DirectorySecurity();
            sec.SetOwner(Admins);sec.SetAccessRuleProtection(true,false);
            var flags=InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit;
            foreach(var who in new[]{Admins,SystemSid,Users})sec.AddAccessRule(new FileSystemAccessRule(who,who==Users?FileSystemRights.ReadAndExecute:FileSystemRights.FullControl,flags,PropagationFlags.None,AccessControlType.Allow));
            Directory.CreateDirectory(path,sec);
        }
        SafePath.Tree(path);
        var acl=Directory.GetAccessControl(path);
        Util.Require(acl.GetOwner(typeof(SecurityIdentifier)).Equals(Admins)&&acl.AreAccessRulesProtected,
          "Папка резервных копий имеет неизвестного владельца или права. Установка остановлена.");
        foreach(FileSystemAccessRule r in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))) {
            if(r.AccessControlType==AccessControlType.Allow&&!r.IdentityReference.Equals(Admins)&&!r.IdentityReference.Equals(SystemSid))
                Util.Require((r.FileSystemRights&~(FileSystemRights.ReadAndExecute|FileSystemRights.Synchronize))==0,"Нет надёжной защиты папки копий от записи. Установка остановлена.");
        }
    }
    internal static void CheckDirectories(Finding s){
        string parent=Path.GetDirectoryName(s.Backup);
        if(Directory.Exists(parent))Folder(parent,false);
        if(Directory.Exists(s.Backup))Folder(s.Backup,false);
    }
    static string SealPath(Finding s){return Path.Combine(s.Backup,"CSP-Russian-1.2.sha256");}
    internal static void CheckSeal(Finding s,bool required){
        if(!s.Adaptive)return;
        var path=SealPath(s);
        if(!File.Exists(path)){
            Util.Require(!required&&!Directory.Exists(path),"Нет контрольной суммы резервных копий. Операция остановлена.");
            return;
        }
        SafePath.Plain(path,false);
        Util.Require(new FileInfo(path).Length==64 && File.ReadAllText(path,Util.Utf)==s.Seal,
          "Набор резервных копий или файлы программы изменились. Установка и восстановление остановлены.");
    }
    static void SaveSeal(Finding s){
        if(!s.Adaptive)return;
        string path=SealPath(s);
        if(!File.Exists(path)){
            string tmp=Temp(s);
            var data=Util.Utf.GetBytes(s.Seal);
            try{SaveExclusive(tmp,data,Util.Sha(data));File.Move(tmp,path);}
            finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        CheckSeal(s,true);
    }
    internal static void Backups(Finding s,Profile p,bool required){
        string parent=Path.GetDirectoryName(s.Backup);
        if(Directory.Exists(parent))Folder(parent,false);
        if(!Directory.Exists(s.Backup)){
            Util.Require(!required,"Нет резервной копии для этой установки. Не меняйте папку программы. Верните её копии на прежнее место.");
            return;
        }
        Folder(s.Backup,false);
        foreach(var f in p.Files.Where(x=>x.Modified)){
            var b=CopyName(s,f);
            if(!File.Exists(b)){
                Util.Require(!required&&!Directory.Exists(b),"Не хватает файла в резервной копии. Восстановление остановлено.");
                continue;
            }
            SafePath.Plain(b,false);
            Util.Require(new FileInfo(b).Length<=16000000&&Util.FileSha(b)==f.En,"Резервная копия "+Util.Short(f.Name)+" повреждена. Изменения заблокированы.");
        }
    }
    static void SaveExclusive(string name,byte[] data,string hash){
        bool created=false;
        try{
            using(var output=File.Open(name,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                created=true;output.Write(data,0,data.Length);output.Flush(true);
            }
            SafePath.Plain(name,false);Util.Require(Util.FileSha(name)==hash,"Не удалось проверить сохранённую копию.");
        }catch{if(created)try{File.Delete(name);}catch{} throw;}
    }
    static string Temp(Finding s){return Path.Combine(s.Backup,"write-"+Guid.NewGuid().ToString("N")+".tmp");}
    static void CheckClosed() {
        if(Detect.Running()) throw new InvalidOperationException("Сохраните работу и закройте CLIP STUDIO PAINT и CLIP STUDIO. Затем повторите проверку.");
    }
    sealed class Operation {
        public Entry F;
        public string Destination,Start,End;
        public byte[] Prior,Next;
    }
    static void Exchange(Finding s,Operation op,bool undo){
        string tmp=Temp(s);
        try{
            string from=undo?op.End:op.Start,to=undo?op.Start:op.End;
            Folder(s.Backup,false);SaveExclusive(tmp,undo?op.Prior:op.Next,to);
            SafePath.Tree(s.Target);SafePath.Plain(op.Destination,false);
            Util.Require(Util.FileSha(op.Destination)==from,"Файл изменился во время операции. Запись остановлена.");
            if(!undo)CheckClosed();
            File.Replace(tmp,op.Destination,null);
            Util.Require(Util.FileSha(op.Destination)==to,"Не прошла контрольная проверка записанного файла.");
        } finally{
            try{if(File.Exists(tmp))File.Delete(tmp);}catch{}
        }
    }
    static bool Clean(Finding s,Profile p){
        try{
            Backups(s,p,true);CheckSeal(s,true);
            foreach(var file in p.Files.Where(f=>f.Modified)){
                var name=CopyName(s,file);
                SafePath.Plain(name,false);Util.Require(Util.FileSha(name)==file.En,"Ошибка копии.");
                File.Delete(name);
            }
            if(s.Adaptive){CheckSeal(s,true);File.Delete(SealPath(s));}
            // Never recurse. Any unrelated contents are left untouched.
            if(Directory.GetFileSystemEntries(s.Backup).Length==0)Directory.Delete(s.Backup,false);
            var parent=Path.GetDirectoryName(s.Backup);
            if(Directory.GetFileSystemEntries(parent).Length==0)Directory.Delete(parent,false);
            return !Directory.Exists(s.Backup);
        }catch{return false;}
    }
    internal static string Apply(Finding previous,Profile p,Action<int,string> report){
        if(!Detect.Admin())throw new InvalidOperationException("Для записи нужны права администратора Windows.");
#if TEST
        string mutexName=@"Local\CspRuTest_"+System.Diagnostics.Process.GetCurrentProcess().Id;
#else
        string mutexName=@"Global\CspRussianSetup_11_Localization";
#endif
        using(var mutex=new Mutex(false,mutexName)){
            bool held=false;
            try{
                try{held=mutex.WaitOne(0);}catch(AbandonedMutexException){held=true;}
                if(!held)throw new InvalidOperationException("Уже запущен другой установщик CSP Russian. Дождитесь его завершения.");
                return ApplyLocked(previous,p,report);
            }finally{if(held)mutex.ReleaseMutex();}
        }
    }
    static string ApplyLocked(Finding previous,Profile p,Action<int,string> report){
#if TEST
        string allowed=Path.Combine(Detect.TestBase,"Стенд");
        Util.Require(string.Equals(Path.GetFullPath(previous.Folder),allowed,StringComparison.OrdinalIgnoreCase),"Изменения разрешены только внутри тестового стенда.");
#endif
        CheckClosed();report(2,"Повторная проверка программы");
        Finding s=Detect.Scan(previous.Folder,p);
        Util.Require(previous.CanChange&&s.CanChange&&s.Action==previous.Action&&s.Stamp==previous.Stamp&&s.ExeHash==previous.ExeHash&&s.Backup==previous.Backup&&
            s.Previous==previous.Previous&&s.Target==previous.Target,
            "Состояние программы изменилось. Файлы не заменены. Выполните проверку ещё раз.");
        var reference=p;
        if(s.Adaptive)p=s.Plan;
        else if(s.Previous==3)p=p.Legacy;
        bool install=s.Action==Mode.Install;
        var ops=new List<Operation>();
        report(6,install?"Подготовка русского текста":"Проверка резервных копий");
        if(!install)Backups(s,p,true);
        foreach(var f in p.Files.Where(x=>x.Modified)){
            string target=Path.Combine(s.Target,f.Name);
            string start=install?f.En:f.Ru,end=install?f.Ru:f.En;
            if(!install&&Util.FileSha(target)==f.En)continue;
            var old=SafePath.Verified(target,start);
            byte[] to=install?Resource.Make(f,old):SafePath.Verified(CopyName(s,f),f.En);
            ops.Add(new Operation{F=f,Destination=target,Start=start,End=end,Prior=old,Next=to});
            report(6+ops.Count*17/p.Modified,"Проверка файлов   "+ops.Count+" / "+p.Modified);
        }
        Util.Require(ops.Count>0,"Изменения уже выполнены.");
        if(install){
            Folder(Path.GetDirectoryName(s.Backup),true);Folder(s.Backup,true);
            SaveSeal(s);
            for(int i=0;i<ops.Count;i++){
                var op=ops[i];string b=CopyName(s,op.F);
                if(!File.Exists(b)){
                    string tmp=Temp(s);
                    try{SaveExclusive(tmp,op.Prior,op.F.En);File.Move(tmp,b);}finally{if(File.Exists(tmp))File.Delete(tmp);}
                }
                report(24+(i+1)*20/ops.Count,"Резервное копирование   "+(i+1)+" / "+ops.Count);
            }
        }
        report(45,"Сверка контрольных сумм оригиналов");Backups(s,p,true);CheckSeal(s,true);
        CheckClosed();
        var touched=new List<Operation>();
        try{
            for(int i=0;i<ops.Count;i++){
                var op=ops[i];CheckClosed();
                touched.Add(op);
                Exchange(s,op,false);
                report(46+(i+1)*42/ops.Count,(install?"Установка перевода":"Возврат оригиналов")+"   "+(i+1)+" / "+ops.Count);
            }
            report(90,"Итоговая проверка всех ресурсов");
            var done=Detect.Scan(s.Folder,reference);
            Util.Require(done.ExeHash==s.ExeHash&&done.Target==s.Target&&done.Seal==s.Seal&&done.Action==(install?Mode.Remove:Mode.Install),"Не удалось подтвердить результат.");
            Backups(s,p,true);
        }catch(Exception e){
            var fails=new List<string>();
            try{report(91,"Возврат к исходному состоянию");}catch{}
            for(int i=touched.Count-1;i>=0;i--){
                var op=touched[i];
                try{
                    SafePath.Tree(s.Target);SafePath.Plain(op.Destination,false);
                    string now=Util.FileSha(op.Destination);
                    if(now==op.Start)continue;
                    if(now!=op.End)throw new InvalidDataException();
                    Exchange(s,op,true);
                }catch{fails.Add(Util.Short(op.F.Name));}
            }
            if(fails.Count>0)throw new InvalidOperationException("Откат неполный. Не запускайте Paint. Повторно откройте мастер для восстановления. Копии сохранены в "+s.Backup);
            throw new InvalidOperationException("Замены отменены. "+Detect.Message(e));
        }
        bool residue=false;
        if(!install){report(96,"Удаление резервных копий после сверки");residue=!Clean(s,p);}
        report(100,"Проверка завершена");
        return residue?"Английские ресурсы восстановлены. В папке копий остались файлы. Проверьте её содержимое.":"";
    }
}
}