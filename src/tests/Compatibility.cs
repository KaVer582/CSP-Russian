#if TEST
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
namespace CspRussian {
internal static partial class Tests {
    static void Capture(string name){
        var capture=Directory.CreateDirectory(Path.Combine(Detect.TestBase,name));
        foreach(var f in p.Files)File.Copy(FileAt(f),Path.Combine(capture.FullName,f.Name));
    }
    static void Check500(string exe){
        var clean=Scan();backup=clean.Backup;
        Run(clean);
        foreach(var f in p.Legacy.Files.Where(x=>x.Modified))
            File.WriteAllBytes(FileAt(f),Resource.Make(f,File.ReadAllBytes(Saved(f))));
        var prev=Scan();
        Check(prev.Action==Mode.Remove&&prev.Previous==3,"5.0.0 public 1.1 recognized");
        Run(prev);
        Verify(false,"old 5.0.0 restored with new installer");
        var main=p.Files.Single(x=>x.Name.StartsWith("742D"));
        var path=FileAt(main);
        var original=File.ReadAllBytes(path);
        var alternative=Simulate(original);
        File.WriteAllBytes(path,alternative);
        var optional=FileAt(p.Files.First(x=>!x.Modified));
        var service=File.ReadAllBytes(optional);
        var untouched=Path.Combine(target,Guid.NewGuid().ToString("D"));
        File.WriteAllText(untouched,"unrelated optional module");
        File.AppendAllText(optional,"other edition");
        var alt=Scan();
        Check(alt.CanChange&&alt.Adaptive&&!alt.ExactSet&&alt.Plan.Count==15284,"5.0.0 alternate menu 742DEA58, two changed labels retained");
        Run(alt);
        Check(File.ReadAllBytes(path).SequenceEqual(Simulate(Resource.Make(main,original))),"5.0.0 new fields untouched");
        Check(File.ReadAllBytes(Saved(main)).SequenceEqual(alternative),"5.0.0 true alternative backed up");
        Run(Scan());
        Check(File.ReadAllText(untouched)=="unrelated optional module"&&File.ReadAllBytes(optional).SequenceEqual(service.Concat(Util.Utf.GetBytes("other edition"))),"alternate 5.0.0 additional and unrelated service modules untouched");
        File.WriteAllBytes(optional,service);File.Delete(untouched);
        Check(File.ReadAllBytes(path).SequenceEqual(alternative),"5.0.0 alternative byte-exact restore");
        File.WriteAllBytes(path,original);
        var standard=target;
        var moved=Path.Combine(root,@"data\resources\locales\en-US");
        Directory.CreateDirectory(Path.GetDirectoryName(moved));
        Directory.Move(target,moved);target=moved;
        var located=Scan();
        Check(located.CanChange&&located.Target==moved&&located.Adaptive,"nonstandard folder found");
        Reject(()=>Run(clean),"changed resource path rejected after confirmation");
        Run(located);
        Verify(true,"relocated 5.0.0 installed");
        var again=Scan();
        Check(again.Action==Mode.Remove&&!again.Report(p).Contains(root),"relocated removal and private report");
        Directory.Move(moved,standard);
        Check(!Scan().CanChange,"backup cannot follow changed location");
        Directory.Move(standard,moved);
        Run(again);Verify(false,"relocated 5.0.0 restored");
        Directory.CreateDirectory(standard);
        File.Copy(FileAt(main),Path.Combine(standard,main.Name));
        Check(!Scan().CanChange&&Scan().Detail.Contains("несколько"),"two English directories require resolution");
        File.Delete(Path.Combine(standard,main.Name));Directory.Delete(standard);
        Directory.Move(moved,standard);target=standard;
        var bogus=Directory.CreateDirectory(Path.Combine(root,@"backup\resources\english")).FullName;
        File.Copy(FileAt(main),Path.Combine(bogus,main.Name));
        Check(Scan().Target==standard&&Scan().CanChange,"backup directory excluded from discovery");
        var second=Path.Combine(Detect.TestBase,"Second");
        Directory.CreateDirectory(second);
        File.Copy(exe,Path.Combine(second,Detect.Paint));
        var both=Layout.Choose(p,new List<string>{root,second},new List<string>{second});
        Check(!both.CanChange&&both.Choices.Count==2&&both.Choices[0]==second,"running copy prioritized, choice required");
        Check(Layout.Advice(clean,both.Active).Contains("другая копия"),"diagnosis detects different copy");
        Check(Layout.Advice(clean,new List<string>{root}).Contains("нет установленного"),"diagnosis of untranslated copy");
        Check(Layout.Advice(clean,new List<string>()).Contains("Откройте"),"diagnosis with no open editor");
        using(var w=new Wizard(p,null)){
            w.Checked(both);SavePage(w,"16");
            clean.Active=both.Active;
            w.Diagnosis(clean);SavePage(w,"17");
            w.Checked(located);SavePage(w,"18");
        }
    }
    static void CheckPreviousAdaptive(){
        foreach(int prior in new[]{2,1}){
            var original=Scan();
            backup=original.Backup;
            Run(original);
            var seal=new StringBuilder("CSPRU2\n"+original.Version+"\n"+original.Folder.ToUpperInvariant()+"\n");
            var spec=prior==2?p.Next.Legacy:p.Legacy;
            foreach(var f in spec.Files.Where(x=>x.Modified)){
                var bytes=File.ReadAllBytes(Saved(f));
                var entry=Resource.Match(f,bytes);
                File.WriteAllBytes(FileAt(f),Resource.Make(entry,bytes));
                if(entry.Modified)seal.Append(entry.Name).Append(entry.En).Append(entry.Ru).Append('\n');
                else File.Delete(Saved(f));
            }
            File.WriteAllText(Path.Combine(backup,"CSP-Russian-1.2.sha256"),Util.Sha(Util.Utf.GetBytes(seal.ToString())),Util.Utf);
            var found=Scan();
            Check(found.Action==Mode.Remove&&found.Previous==prior&&found.Plan.Count==(prior==1?4596:15577),"recognized genuine 1.2 beta "+prior+" plan "+found.Detail);
            Run(found);
            Check(p.Next.Files.All(x=>Util.FileSha(FileAt(x))==x.En)&&!Directory.Exists(backup),"restored 1.2 beta "+prior+" originals");
        }
    }
    static byte[] Renumber(byte[] data){
        // Independently edit IDs in a copy. All offsets, binary fields,
        // text lengths and section identifiers must remain correct.
        byte[] copy=(byte[])data.Clone();
        int groups=Read32(data,8);
        using(var stream=new MemoryStream(copy,true)){
            for(int i=0;i<Read32(data,groups);i++){
                int grp=groups+4+i*12;
                stream.Position=grp;Write32(stream,checked(Read32(data,grp)+30000));
                int sections=Read32(data,grp+4);
                for(int j=0;j<Read32(data,sections);j++){
                    int sub=sections+4+j*12;
                    if(Read32(data,sub)!=1)continue;
                    int fields=Read32(data,sub+4);
                    for(int n=0;n<Read32(data,fields);n++){
                        int field=fields+4+n*12;
                        stream.Position=field;Write32(stream,checked(Read32(data,field)+50000));
                    }
                }
            }
        }
        return copy;
    }
    static void UnknownBuild(string[] args,Profile expected){
        string parent=Detect.TestBase,savedRoot=root,savedTarget=target;
        var top=Path.Combine(parent,"Disk");
        Detect.TestBase=Path.Combine(top,@"Art\Portable\Apps");
        root=Path.Combine(Detect.TestBase,"Стенд");
        target=Path.Combine(root,@"Data\Resources\Languages\EN_us");
        Directory.CreateDirectory(target);
        var exe=Path.Combine(root,Detect.Paint);
        File.Copy(args[11],exe);
        var hashes=new Dictionary<string,string>();var outcomes=new Dictionary<string,string>();
        foreach(var f in expected.Files){
            byte[] data=File.ReadAllBytes(Path.Combine(args[10],f.Name));
            var final=Resource.Make(f,data);
            if(f.Name.StartsWith("742D")||f.Name.StartsWith("E79C")){
                data=Renumber(data);final=Renumber(final);
            }
            File.WriteAllBytes(FileAt(f),data);
            hashes[f.Name]=Util.Sha(data);outcomes[f.Name]=Util.Sha(final);
        }
        foreach(string other in new[]{"Backup","Windows","Downloads"}){
            var dir=Directory.CreateDirectory(Path.Combine(top,other));
            File.Copy(exe,Path.Combine(dir.FullName,Detect.Paint));
        }
        var invalid=Directory.CreateDirectory(Path.Combine(top,"Unrelated"));
        File.Copy(typeof(Tests).Assembly.Location,Path.Combine(invalid.FullName,Detect.Paint));
        var paths=new List<string>();
        Discovery.Search(paths,new[]{top},delegate{return true;});
        Check(paths.Count==0,"cancel disk search");
        Discovery.Search(paths,new[]{top,top},delegate{return false;});
        Check(paths.Count==1&&paths[0]==root,"deep search identifies only Paint, ignores backups, system directories and wrong products");
        var found=Layout.Choose(p,paths,new List<string>());
        Check(found.CanChange&&found.Target==target&&found.Version=="5.3.7.0"&&!found.ExactSet&&found.Plan.Count==15583&&found.Relocated==14050,
            "synthetic 5.x with renamed groups, fields and folders "+found.Detail+" moved "+found.Relocated);
        Check(!found.Report(p).Contains(root)&&!found.Report(p).Contains("Portable"),"report contains no installation path");
        using(var w=new Wizard(p,null)){w.Checked(found);SavePage(w,"22");}
        Run(found);
        Check(expected.Files.All(f=>Util.FileSha(FileAt(f))==outcomes[f.Name]),"renumbered build matches independent Russian result in all 39 resources");
        Run(Scan());
        Check(expected.Files.All(f=>Util.FileSha(FileAt(f))==hashes[f.Name])&&!Directory.Exists(found.Backup),"renumbered build restored in full");
        root=savedRoot;target=savedTarget;Detect.TestBase=parent;
    }
    static void Check521(string[] args,string exe){
        var profile=p.Next.Next.Next;
        File.Copy(args[12],exe,true);
        string digest=Util.FileSha(exe);
        foreach(var f in profile.Files)File.Copy(Path.Combine(args[13],f.Name),FileAt(f),true);
        var original=Scan();
        backup=original.Backup;
        Check(original.Action==Mode.Install&&original.Version=="5.2.1.0"&&original.ExactSet&&original.Plan.Count==15860&&original.Plan.Modified==26,"5.2.1 real corpus "+original.Detail);
        using(var w=new Wizard(p,null)){w.Checked(original);SavePage(w,"23");w.Confirm();SavePage(w,"24");}
        var writes=profile.Files.Where(f=>f.Modified).ToList();
        using(var handle=File.Open(FileAt(writes.Last()),FileMode.Open,FileAccess.Read,FileShare.Read))
            Reject(()=>Run(original),"5.2.1 forced late file lock");
        Check(profile.Files.All(f=>Util.FileSha(FileAt(f))==f.En),"5.2.1 full rollback");
        Run(Scan());
        Check(profile.Files.All(f=>Util.FileSha(FileAt(f))==f.Ru),"5.2.1 verified 39 hashes");
        Check(writes.All(f=>Util.FileSha(Saved(f))==f.En),"5.2.1 backup hashes");
        Capture("result521");
        var translated=Scan();
        Check(translated.Action==Mode.Remove,"5.2.1 removal detected");
        File.AppendAllText(Saved(writes.Last()),"bad");
        Check(!Scan().CanChange,"5.2.1 corrupt backup does not restore");
        File.Copy(Path.Combine(args[13],writes.Last().Name),Saved(writes.Last()),true);
        Run(Scan());
        Check(profile.Files.All(f=>Util.FileSha(FileAt(f))==f.En)&&!Directory.Exists(backup)&&Util.FileSha(exe)==digest,"5.2.1 all original hashes, EXE unchanged");
        foreach(var f in p.Files)File.Copy(Path.Combine(args[0],f.Name),FileAt(f),true);
    }
    static void Check515(string[] args,string exe){
        var profile=p.Next.Next;
        File.Copy(args[9],exe,true);
        foreach(var f in profile.Files)File.Copy(Path.Combine(args[10],f.Name),FileAt(f),true);
        int right=0,bad=0,moved=0;
        foreach(var f in profile.Files.Where(x=>x.Modified)){
            var input=File.ReadAllBytes(FileAt(f));
            var pair=new[]{p.Files.Single(x=>x.Name==f.Name),p.Next.Files.Single(x=>x.Name==f.Name)};
            var result=Resource.Resolve(pair,input);
            moved+=result.Relocated;
            foreach(var x in result.Changes){
                string val;
                if(f.Changes.TryGetValue(x.Key,out val)&&val==x.Value)right++;
                else bad++;
            }
            Resource.Make(result,input);
        }
        Check(bad==0&&right==15577,"blind 5.1.5 with 5.0.0 + 5.1.2 only, "+right+" right, "+bad+" incorrect, "+moved+" moved");
        var before=Scan();backup=before.Backup;
        Check(before.Version=="5.1.5.0"&&before.Action==Mode.Install&&before.Plan.Count==15583&&before.Plan.Modified==26,"5.1.5 with new phrases");
        using(var w=new Wizard(p,null)){
            w.Checked(before);SavePage(w,"19");w.Confirm();SavePage(w,"20");
            w.Complete("");SavePage(w,"21");
        }
        var modified=profile.Files.Where(f=>f.Modified).ToList();
        using(var fd=File.Open(FileAt(modified.Last()),FileMode.Open,FileAccess.Read,FileShare.Read))
            Reject(()=>Run(before),"5.1.5 forced file lock");
        Check(profile.Files.All(f=>Util.FileSha(FileAt(f))==f.En),"5.1.5 rollback all 39");
        Run(Scan());
        Check(profile.Files.All(f=>Util.FileSha(FileAt(f))==f.Ru),"5.1.5 all 39 result hashes");
        Check(modified.All(f=>Util.FileSha(Saved(f))==f.En),"5.1.5 backup checks");
        Capture("result515");
        var after=Scan();
        Check(after.Action==Mode.Remove&&Layout.Advice(after,new List<string>{root}).Contains("English"),"5.1.5 translated editor diagnosis");
        Run(after);
        Check(profile.Files.All(f=>Util.FileSha(FileAt(f))==f.En)&&!Directory.Exists(backup),"5.1.5 restored all 39 and cleaned");
        UnknownBuild(args,profile);
        // Same word can have different meanings. Two conflicting votes must never produce a replacement.
        var left=new Entry{En="a"};var rightSpec=new Entry{En="b"};var targetSpec=new Entry();
        for(uint i=1;i<=3;i++){
            string hash=Util.Sha(Util.Utf.GetBytes("word"+i));
            foreach(var side in new[]{left,rightSpec}){
                side.Corpus.Add(new Field(i,hash));side.English[i]=hash;
                side.Changes[i]=i==2?(side==left?"Кисть":"Щётка"):"Сосед "+i;
            }
            targetSpec.Corpus.Add(new Field((10UL<<32)+i,hash));
        }
        Context.Select(new[]{left,rightSpec},targetSpec);
        Check(targetSpec.Count==2&&!targetSpec.Changes.ContainsKey((10UL<<32)+2),"ambiguity veto even on matching neighbors");
        foreach(var f in p.Files)File.Copy(Path.Combine(args[0],f.Name),FileAt(f),true);
    }
}
}
#endif