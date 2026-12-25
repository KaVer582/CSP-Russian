using System;
using System.IO;
using System.Linq;
namespace CspRussian {
internal static class Cross {
    static int Main(string[] args){
        var p=Profile.Load();
        var all=new[]{p,p.Next,p.Next.Next,p.Next.Next.Next}.Take(args.Length).ToArray();
        int errors=0;
        for(int i=0;i<all.Length;i++){
            int exact=0,bad=0,moved=0;
            foreach(var f in all[i].Files.Where(x=>x.Modified)){
                var input=File.ReadAllBytes(Path.Combine(args[i],f.Name));
                var pair=all.Where(pr=>pr!=all[i]).Select(pr=>pr.Files.First(x=>x.Name==f.Name)).ToArray();
                var result=Resource.Resolve(pair,input);
                moved+=result.Relocated;
                foreach(var x in result.Changes){
                    string val;
                    if(f.Changes.TryGetValue(x.Key,out val)&&val==x.Value)exact++;
                    else if(bad++<8)Console.WriteLine("ERROR "+f.Name.Substring(0,6)+" "+(x.Key>>32)+" "+(uint)x.Key+" "+x.Value+" expected "+val);
                }
                Resource.Make(result,input);
            }
            Console.WriteLine("Withheld {0}: {1} matching, {2} different, {3} relocated, {4} not matched",all[i].Version,exact,bad,moved,all[i].Count-exact);
            int[] minimum={15206,15577,15577,15566};
            if(exact<minimum[i])throw new Exception("Coverage regression: "+all[i].Version);
            errors+=bad;
        }
        return errors==0?0:1;
    }
}
}