#if TEST
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
namespace CspRussian {
internal static class Tests {
    static Profile p;
    static string root,target,work,backup;
    static int checks;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception("FAIL "+name);
        checks++;Console.WriteLine("OK "+name);
    }
    static string FileAt(Entry x){return Path.Combine(target,x.Name);}
    static string Saved(Entry x){return Path.Combine(backup,x.Name);}
    static Finding Scan(){return Detect.Scan(root,p);}
    static void Verify(bool russian,string label){
        Check(p.Files.All(f=>Util.FileSha(FileAt(f))==(russian?f.Ru:f.En)),label);
    }
    static void Run(Finding s){
        int n=0;
        string note=Store.Apply(s,p,delegate(int v,string t){if(v<n||t.Length==0)throw new Exception("Progress");n=v;});
        if(n!=100)throw new Exception("Incomplete");
        if(!String.IsNullOrEmpty(note))Console.WriteLine(note);
    }
    static void Reject(Action act,string label){
        try{act();}
        catch(InvalidOperationException){Check(true,label);return;}
        catch(InvalidDataException){Check(true,label);return;}
        throw new Exception("Rejection expected for "+label);
    }
    static void ForceHandles(Control c){
        if(!c.IsHandleCreated){IntPtr handle=c.Handle;}
        foreach(Control sub in c.Controls)ForceHandles(sub);
    }
    static void SavePage(Wizard w,string name){
        ForceHandles(w);
        using(Bitmap b=new Bitmap(w.Width,w.Height)){
            w.DrawToBitmap(b,new Rectangle(0,0,w.Width,w.Height));
            b.Save(Path.Combine(work,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void Screens(Finding s){
        using(var w=new Wizard(p,null)){
            w.CreateControl();SavePage(w,"01");
            w.Checked(s);SavePage(w,"02");w.Confirm();SavePage(w,"03");
            w.Progress();w.UpdateBar(65,"Установка перевода   12 / 26");SavePage(w,"04");
            w.Complete("");SavePage(w,"05");
            w.Failure("Сохраните работу и закройте CLIP STUDIO PAINT и CLIP STUDIO. Затем повторите проверку.");SavePage(w,"06");
            w.Checked(Detect.Scan(null,p));SavePage(w,"07");
        }
        Check(true,"five wizard pages, failure and manual selection rendered");
    }
    [STAThread] static int Main(string[] args){
        try{
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            work=Path.GetFullPath(args[1]);
            p=Profile.Load();
            Check(p.Count==15286&&p.Modified==26&&p.Files.Count==39,"release profile 39 / 26 / 15286");
            Reject(()=>Profile.Parse("CSPRU1\tbad"),"malformed payload");
            string fixture=Path.Combine(work,"T"+Guid.NewGuid().ToString("N").Substring(0,8));
            if(Directory.Exists(fixture)||File.Exists(fixture))throw new Exception("Existing fixture");
            Detect.TestBase=fixture;
            root=Path.Combine(fixture,"Стенд");
            target=Path.Combine(root,@"resource\english");
            Directory.CreateDirectory(target);
            SafePath.Tree(target);
            Check(Scan().Action==Mode.Blocked,"missing application");
            var exe=Path.Combine(root,Detect.Paint);
            File.Copy(typeof(Tests).Assembly.Location,exe);
            Check(Scan().Action==Mode.Blocked&&Scan().Version!="5.0.0.0","incompatible application version");
            File.Copy(args[2],exe,true);
            string exeSha=Util.FileSha(exe);
            Check(Detect.FromFolder(root)==root,"manual path");
            foreach(var x in p.Files){
                string source=Path.Combine(args[0],x.Name);
                if(Util.FileSha(source)!=x.En)throw new Exception("Invalid reference original "+x.Name);
                File.Copy(source,FileAt(x));
            }
            var brush=Path.Combine(root,"untouched.sut");
            File.WriteAllText(brush,"sentinel");
            string brushSha=Util.FileSha(brush);
            Finding en=Scan();
            backup=en.Backup;
            Check(en.Action==Mode.Install&&en.Version=="5.0.0.0","compatible fixture "+en.Detail);
            Screens(en);
            var backupParent=Path.GetDirectoryName(backup);
            Directory.CreateDirectory(backupParent);
            Check(!Scan().CanChange,"foreign backup folder ownership or permissions");
            Directory.Delete(backupParent,false);
            var modified=p.Files.Where(x=>x.Modified).ToList();
            var first=modified[0];var fourth=modified[3];
            string a=FileAt(first),lockName=FileAt(fourth);
            string extra=Path.Combine(target,"extra.txt");
            File.WriteAllText(extra,"unrelated");
            Check(!Scan().CanChange,"extra file blocks installation");
            File.Delete(extra);
            File.Move(a,a+".saved");
            Check(!Scan().CanChange,"missing resource blocks installation");
            File.Move(a+".saved",a);
            var original=File.ReadAllBytes(a);
            var tampered=(byte[])original.Clone();tampered[tampered.Length-1]^=1;
            Reject(()=>Resource.Make(first,tampered),"tampered resource rejected by patcher");
            var untouched=p.Files.First(x=>!x.Modified);
            string unchanged=FileAt(untouched);var unBytes=File.ReadAllBytes(unchanged);
            File.AppendAllText(unchanged,"foreign");
            Check(!Scan().CanChange,"unknown resource even in read-only subset");
            File.WriteAllBytes(unchanged,unBytes);
            File.AppendAllText(a,"unknown");
            Check(!Scan().CanChange,"unknown resource blocks installation");
            Reject(()=>Run(en),"changed after confirmation");
            File.WriteAllBytes(a,original);
            Detect.TestRunning=true;
            Reject(()=>Run(en),"Paint running");
            Detect.TestRunning=false;
            Verify(false,"no changes before compatibility checks");
            int reached=0;
            using(var fd=File.Open(lockName,FileMode.Open,FileAccess.Read,FileShare.Read))
                Reject(()=>Store.Apply(en,p,(n,t)=>{if(n<90)reached=Math.Max(reached,n);}),"forced file lock during install");
            Check(reached>=49&&reached<88,"installation had already replaced files");
            Verify(false,"install rollback all 39 SHA-256");
            Check(modified.All(x=>Util.FileSha(Saved(x))==x.En),"26 backups intact");
            int mid=0;
            try{
                Reject(()=>Store.Apply(Scan(),p,(n,t)=>{
                    if(n>=58&&n<90){Detect.TestRunning=true;mid=n;}
                }),"Paint started during installation");
            }finally{Detect.TestRunning=false;}
            Check(mid>=58&&mid<90,"interrupted after partial writes");
            Verify(false,"rollback after running-process signal");
            Run(Scan());Verify(true,"installation matches all 39 expected SHA-256");
            var ru=Scan();
            Check(ru.Action==Mode.Remove,"automatic uninstall detection");
            using(var w=new Wizard(p,null)){w.Checked(ru);w.Confirm();SavePage(w,"08");w.Complete("");SavePage(w,"09");}
            Check(Directory.GetAccessControl(backup).AreAccessRulesProtected,"protected backup ACL");
            var copied=Saved(first);
            File.AppendAllText(copied,"corrupt");
            Check(!Scan().CanChange,"corrupt backup blocked");
            Reject(()=>Run(ru),"corrupt backup after confirmation");
            Verify(true,"corrupt backup never applied");
            File.Delete(copied);
            Check(!Scan().CanChange,"missing backup blocked");
            File.WriteAllBytes(copied,original);
            reached=0;
            using(var fd=File.Open(lockName,FileMode.Open,FileAccess.Read,FileShare.Read))
                Reject(()=>Store.Apply(ru,p,(n,t)=>{if(n<90)reached=Math.Max(reached,n);}),"forced file lock during restore");
            Check(reached>=49&&reached<88,"restore had already replaced files");
            Verify(true,"uninstall rollback all 39 SHA-256");
            File.WriteAllBytes(a,original);
            Check(Scan().Action==Mode.Recover,"interrupted install is recoverable");
            var foreign=Path.Combine(backup,"other.txt");
            File.WriteAllText(foreign,"keep");
            Run(Scan());Verify(false,"partial recovery all 39 SHA-256");
            Check(File.ReadAllText(foreign)=="keep"&&modified.All(x=>!File.Exists(Saved(x))),"unrelated file left intact");
            File.Delete(foreign);
            Run(Scan());Verify(true,"reinstall");
            Run(Scan());Verify(false,"full uninstall, all 39 SHA-256");
            Check(!Directory.Exists(backup)&&!Directory.Exists(Path.GetDirectoryName(backup)),"installer copies removed");
            Check(Util.FileSha(brush)==brushSha&&Util.FileSha(exe)==exeSha,"user file and EXE untouched");
            Check(Scan().Action==Mode.Install,"clean state after uninstall");
            Console.WriteLine("PASS "+checks+" checks");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
}
#endif
