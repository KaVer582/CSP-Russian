#if TEST
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
namespace CspRussian {
internal static partial class Tests {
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
        if(w.page!=1){
            string[] ids={"AuthorCard","AuthorPortrait","AuthorProfile","AuthorProject","AuthorTelegram","AuthorTikTok"};
            Check(ids.All(id=>w.Controls.Find(id,true).Length==0),"page "+name+" has no repeated author links");
        }
        ForceHandles(w);
        using(Bitmap b=new Bitmap(w.Width,w.Height)){
            w.DrawToBitmap(b,new Rectangle(0,0,w.Width,w.Height));
            b.Save(Path.Combine(work,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void CheckLinks(Wizard w,string page){
        var sent=new List<string>();
        w.TestNavigate=sent.Add;
        string[] names={"AuthorProfile","AuthorProject","AuthorTelegram","AuthorTikTok"};
        string[] urls={"https://github.com/KaVer582","https://github.com/KaVer582/CSP-Russian",
            "https://t.me/kaverpyknyl","https://www.tiktok.com/@kaver528?_r=1&_t=ZS-9CWDYZtAJGf"};
        var card=w.Controls.Find("AuthorCard",true).Single();
        Check(card.Controls.OfType<Label>().Any(l=>l.Text=="Автор — KaVer")&&card.Parent.ClientRectangle.Contains(card.Bounds),
            page+" visible author attribution");
        for(int i=0;i<names.Length;i++){
            var link=(Wizard.CreditLink)card.Controls.Find(names[i],true).Single();
            Check(link.TabStop&&link.Enabled&&link.Links.Count==1&&link.Links[0].Length==link.Text.Length&&
                card.ClientRectangle.Contains(link.Bounds)&&((string)link.Links[0].LinkData)==urls[i],
                page+" "+names[i]+" destination and bounds");
            link.SimulateClick();
        }
        Check(sent.SequenceEqual(urls),page+" four clicks dispatched once in order, no network");
        var face=(Wizard.PortraitButton)card.Controls.Find("AuthorPortrait",true).Single();
        Check(face.TabStop&&face.Enabled&&card.ClientRectangle.Contains(face.Bounds)&&
            !card.Controls.Cast<Control>().Any(c=>c!=face&&face.Bounds.IntersectsWith(c.Bounds)),
            page+" KaVer avatar fits and does not overlap links");
        face.SimulateClick();
        Check(sent.Count==5&&sent.Last()==urls[0],page+" avatar opens GitHub profile once");
    }
    static void Screens(Finding s){
        using(var w=new Wizard(p,null)){
            w.CreateControl();SavePage(w,"01");CheckLinks(w,"welcome");
            w.Checked(s);SavePage(w,"02");w.Confirm();SavePage(w,"03");
            w.Progress();w.UpdateBar(65,"Установка перевода   12 / 26");SavePage(w,"04");
            w.Complete("");SavePage(w,"05");
            w.Failure("Сохраните работу и закройте CLIP STUDIO PAINT и CLIP STUDIO. Затем повторите проверку.");SavePage(w,"06");
            w.Checked(Detect.Scan(null,p));SavePage(w,"07");
        }
        Check(true,"five wizard pages, failure and manual selection rendered");
    }
    // Independent fixture writer. Add a row, change two labels, retain all other fields.
    static int Read32(byte[] b,int at){return b[at]*16777216+b[at+1]*65536+b[at+2]*256+b[at+3];}
    static void Write32(Stream s,int v){for(int i=24;i>=0;i-=8)s.WriteByte((byte)(v>>i));}
    static byte[] Simulate(byte[] input){
        using(var s=new MemoryStream()){
            Rewrite(input,0,"",s);
            return s.ToArray();
        }
    }
    static void Rewrite(byte[] b,int at,string path,MemoryStream s){
        int n=Read32(b,at);
        bool edit=path=="/1/13/1";
        int total=n+(edit?1:0);
        Write32(s,total);
        long header=s.Position;
        s.Position=header+12*total;
        for(int i=0;i<total;i++){
            int h=at+4+12*i,id=i<n?Read32(b,h):900001;
            int off=i<n?Read32(b,h+4):0,len=i<n?Read32(b,h+8):0;
            int start=(int)s.Position;
            string sub=path+"/"+id;
            if(edit&&(id==320||id==324||i==n)){
                string z=id==320?"File (new %s)":id==324?"Edit ":"File";
                var data=Util.Utf.GetBytes(z);
                Write32(s,data.Length);s.Write(data,0,data.Length);
            }else if(sub=="/1"||sub.StartsWith("/1/")&&sub.Count(x=>x=='/')<4)
                Rewrite(b,off,sub,s);
            else s.Write(b,off,len);
            int after=(int)s.Position;
            s.Position=header+i*12;
            Write32(s,id);Write32(s,start);Write32(s,after-start);
            s.Position=after;
        }
    }
    static void AdaptiveTests(string exe,string fixture){
        File.Copy(fixture,exe,true);
        string digest=Util.FileSha(exe);
        var main=p.Files.Single(x=>x.Name.StartsWith("742D"));
        string a=FileAt(main);
        var orig=File.ReadAllBytes(a);
        var keys=main.Unique.GroupBy(x=>x>>32).First(g=>g.Count()>=3).Take(3).ToArray();
        var shifted=new Entry{Name=main.Name};
        foreach(var k in keys){
            ulong j=k+(k==keys[2]?7000000UL:8000000UL);
            shifted.Unique.Add(j);
            shifted.Changes.Add(j,main.Changes[k]);shifted.English.Add(j,main.English[k]);
        }
        var matched=Resource.Match(shifted,orig);
        Resource.Expand(shifted,matched,orig);
        Check(matched.Count==2&&matched.Changes.ContainsKey(keys[0])&&matched.Changes.ContainsKey(keys[1])&&!matched.Changes.ContainsKey(keys[2]),"two consistent shifts required, isolated move skipped");
        var en=Simulate(orig);
        var expected=Simulate(Resource.Make(main,orig));
        var all=Scan();
        Check(all.Action==Mode.Install&&all.Version=="5.1.0.0"&&all.Plan.Count==15286,"5.1.0 metadata, unchanged resources");
        File.WriteAllBytes(a,en);
        Reject(()=>Run(all),"stale adaptive confirmation");
        var extra=Path.Combine(target,Guid.NewGuid().ToString());
        File.WriteAllText(extra,"unrecognized future module");
        string extraHash=Util.FileSha(extra);
        var current=Scan();
        Check(current.Action==Mode.Install&&current.Plan.Count==15284&&current.Plan.Modified==26,"5.1.0 two changed fields skipped "+current.Detail);
        Check(current.Report(p).Contains("15284")&&!current.Report(p).Contains(root)&&!current.Report(p).Contains(work),"report counts without local paths");
        using(var w=new Wizard(p,null)){
            w.Checked(current);SavePage(w,"10");w.Confirm();SavePage(w,"11");
            w.Progress();w.UpdateBar(72,"Установка перевода   16 / 26");w.Complete("");SavePage(w,"12");
        }
        backup=current.Backup;
        var bad=(byte[])en.Clone();bad[0]=255;
        File.WriteAllBytes(a,bad);
        Check(!Scan().CanChange,"5.1.0 broken index blocked");
        File.WriteAllBytes(a,expected);
        Check(!Scan().CanChange,"5.1.0 translation without backups blocked");
        File.WriteAllBytes(a,en);
        File.Move(a,Path.Combine(root,"missingCore"));
        Check(!Scan().CanChange,"no English core detected");
        File.Move(Path.Combine(root,"missingCore"),a);
        var small=p.Files.First(x=>x.Modified);
        File.Move(FileAt(small),Path.Combine(root,"absent"));
        var partial=Scan();
        Check(partial.Action==Mode.Install&&partial.Plan.Count==15284-small.Count,"absent optional module skipped");
        File.Move(Path.Combine(root,"absent"),FileAt(small));
        var locked=p.Files.Where(x=>x.Modified).Last();
        using(var handle=File.Open(FileAt(locked),FileMode.Open,FileAccess.Read,FileShare.Read))
            Reject(()=>Run(current),"5.1.0 forced late failure");
        Check(File.ReadAllBytes(a).SequenceEqual(en)&&Scan().Action==Mode.Install,"5.1.0 rollback keeps new fields");
        Run(Scan());
        Check(File.ReadAllBytes(a).SequenceEqual(expected),"byte-exact 5.1 output including changed and new fields");
        Check(Util.FileSha(extra)==extraHash&&Util.FileSha(exe)==digest,"unknown resource and executable preserved");
        Check(File.ReadAllBytes(Saved(main)).SequenceEqual(en),"backup is the actual 5.1 file");
        var ru=Scan();
        Check(ru.Action==Mode.Remove&&ru.Plan.Count==15284,"5.1.0 uninstall detection");
        var seal=Path.Combine(backup,"CSP-Russian-1.2.sha256");
        var bytes=File.ReadAllBytes(seal);
        File.WriteAllText(seal,new string('0',64));
        Check(!Scan().CanChange,"corrupt plan digest blocked");
        File.WriteAllBytes(seal,bytes);
        File.WriteAllBytes(Saved(main),orig);
        Check(!Scan().CanChange,"5.0 backup substituted for 5.1 blocked");
        File.WriteAllBytes(Saved(main),en);
        File.WriteAllBytes(a,orig);
        Check(!Scan().CanChange,"post-install resource change blocked");
        File.WriteAllBytes(a,expected);
        File.Copy(Saved(small),FileAt(small),true);
        Check(Scan().Action==Mode.Recover,"interrupted adaptive restoration");
        Run(Scan());
        Check(File.ReadAllBytes(a).SequenceEqual(en)&&!Directory.Exists(backup),"5.1.0 recovery and cleanup");
        Run(Scan());Run(Scan());
        Check(p.Files.All(x=>Util.FileSha(FileAt(x))==(x==main?Util.Sha(en):x.En))&&Util.FileSha(extra)==extraHash,
            "all 40 fixture files exact after 5.1.0 reinstall and uninstall");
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
            Capture("result500");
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
            Check500(exe);
            if(args.Length>=9){
                File.Copy(args[7],exe,true);
                var hash512=Util.FileSha(exe);
                foreach(var file in p.Next.Files)File.Copy(Path.Combine(args[8],file.Name),FileAt(file),true);
                Check(p.Next.Files.All(x=>Util.FileSha(FileAt(x))==x.En),"5.1.2 known English set");
                Check(p.Files.Where(x=>x.Modified).Sum(x=>Resource.Match(x,File.ReadAllBytes(FileAt(x))).Count)==4596,"5.1.2 beta 1 baseline 4596");
                // An existing beta 1 installation must never get a second layer of patches.
                var oldCore=p.Files.Single(x=>x.Name.StartsWith("742D"));
                var original512=File.ReadAllBytes(FileAt(oldCore));
                File.WriteAllBytes(FileAt(oldCore),Resource.Make(Resource.Match(oldCore,original512),original512));
                Check(!Scan().CanChange,"5.1.2 beta 1 overlay blocked without backups");
                File.WriteAllBytes(FileAt(oldCore),original512);
                var check512=Scan();
                Check(check512.Action==Mode.Install&&check512.Version=="5.1.2.0"&&check512.Plan.Count==15577&&check512.Plan.Modified==26,"5.1.2 detection "+check512.Detail);
                Check(check512.Report(p).Contains("15577")&&!check512.Report(p).Contains(root),"5.1.2 privacy");
                backup=check512.Backup;
                using(var w=new Wizard(p,null)){
                    w.Checked(check512);SavePage(w,"13");w.Confirm();SavePage(w,"14");
                    w.Progress();w.UpdateBar(72,"Установка перевода   16 / 26");w.Complete("");SavePage(w,"15");
                }
                var writes=p.Next.Files.Where(x=>x.Modified).ToList();
                using(var fd=File.Open(FileAt(writes.Last()),FileMode.Open,FileAccess.Read,FileShare.Read))
                    Reject(()=>Run(check512),"5.1.2 forced late file lock");
                Check(p.Next.Files.All(x=>Util.FileSha(FileAt(x))==x.En),"5.1.2 rollback 39 original hashes");
                Run(Scan());
                Check(writes.All(x=>Util.FileSha(Saved(x))==x.En),"5.1.2 all 26 backup hashes");
                Check(p.Next.Files.All(x=>Util.FileSha(FileAt(x))==x.Ru),"5.1.2 all 39 translated result hashes");
                var capture=Directory.CreateDirectory(Path.Combine(fixture,"result512"));
                foreach(var file in p.Next.Files)File.Copy(FileAt(file),Path.Combine(capture.FullName,file.Name));
                Check(Scan().Action==Mode.Remove,"5.1.2 removal detected");
                File.AppendAllText(Saved(writes.First()),"corrupt");
                Check(!Scan().CanChange,"5.1.2 corrupt backup blocked");
                File.Copy(Path.Combine(args[8],writes.First().Name),Saved(writes.First()),true);
                Run(Scan());
                Check(p.Next.Files.All(x=>Util.FileSha(FileAt(x))==x.En)&&!Directory.Exists(backup),"5.1.2 all 39 restored, backup removed");
                Check(Util.FileSha(exe)==hash512 && Util.FileSha(brush)==brushSha,"5.1.2 EXE and user file untouched");
                CheckPreviousAdaptive();
                File.Copy(args[5],exe,true);
                var preview=Scan();
                Check(preview.Version=="5.2.0.0"&&preview.Action==Mode.Install&&preview.Plan.Count==15577,"5.2 metadata selects 5.1.2 resources");
                Run(preview);
                Check(p.Next.Files.All(x=>Util.FileSha(FileAt(x))==x.Ru),"5.2 fixture install with 5.1.2 files");
                Run(Scan());
                Check(p.Next.Files.All(x=>Util.FileSha(FileAt(x))==x.En),"5.2 fixture restored with 5.1.2 files");
                foreach(var file in p.Files)File.Copy(Path.Combine(args[0],file.Name),FileAt(file),true);
            }
            if(args.Length>=11)Check515(args,exe);
            if(args.Length>=14)Check521(args,exe);
            AdaptiveTests(exe,args[3]);
            string[] versions={"5.0.1.0","5.2.0.0","6.0.0.0"};
            for(int i=0;i<versions.Length;i++){
                File.Copy(args[4+i],exe,true);
                var scan=Scan();
                var main=FileAt(p.Files.Single(x=>x.Name.StartsWith("742D")));
                var hash=Util.FileSha(main);
                Check(scan.CanChange&&scan.Adaptive&&scan.Version==versions[i]&&scan.Plan.Count==15284,"adaptive detection "+versions[i]);
                Run(scan);
                Check(Scan().Action==Mode.Remove&&Util.FileSha(main)!=hash,"adaptive install "+versions[i]);
                Run(Scan());
                Check(Util.FileSha(main)==hash&&!Directory.Exists(scan.Backup),"adaptive restore "+versions[i]);
            }
            Console.WriteLine("PASS "+checks+" checks");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
}
#endif