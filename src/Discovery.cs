using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;

namespace CspRussian {
internal static class Discovery {
    static readonly HashSet<string> Exclude=new HashSet<string>(new[]{
        "Windows","Windows.old","WindowsApps","WinSxS","Recovery","Users","Documents and Settings",
        "System Volume Information","ProgramData","Config.Msi","AppData","Documents","Desktop","Downloads",
        "Pictures","Videos","Music","OneDrive","Temp","tmp","cache","node_modules","CSP Russian Backups",
        "backup","backups","Материалы","Документы","Загрузки","Изображения","Резервные копии"
    },StringComparer.OrdinalIgnoreCase);
    // Search only directory names and the single, fixed Paint executable name.
    // No ShellExecute, drive-wide file enumeration, or traversal of junctions.
    static bool Allowed(string path){
        if(path.Length>=185)return false;
        string name=Path.GetFileName(path);
        if(name.StartsWith(".")||name.StartsWith("$")||Exclude.Contains(name))return false;
        var flags=File.GetAttributes(path);
        return (flags&(FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Hidden))==0;
    }
    static bool App(string folder){
        string path=Path.Combine(folder,Detect.Paint);
        if(!File.Exists(path))return false;
        SafePath.Plain(path,false);
        return Detect.Identity(FileVersionInfo.GetVersionInfo(path));
    }
    internal static string Describe(string dir,int index,bool active){
        string label=(index+1)+". "+(active?"Открыта   ":"");
        try{
            string exe=Path.Combine(dir,Detect.Paint);
            SafePath.Tree(SafePath.Normal(dir));SafePath.Plain(exe,false);
            var v=FileVersionInfo.GetVersionInfo(exe);
            label+=v.FileMajorPart+"."+v.FileMinorPart+"."+v.FileBuildPart+"    ";
        }catch(Exception){}
        return label+(dir.Length>41?dir.Substring(0,3)+"…"+dir.Substring(dir.Length-35):dir);
    }
    internal static List<string> Roots(){
        var roots=new List<string>();
        foreach(var d in DriveInfo.GetDrives()){
            try{
                if(d.DriveType!=DriveType.Fixed||!d.IsReady||d.DriveFormat!="NTFS")continue;
                roots.Add(d.Name);
                foreach(var name in new[]{"Program Files","Program Files (x86)","Apps","Programs","Portable","CELSYS"})
                    if(Directory.Exists(Path.Combine(d.Name,name)))roots.Add(Path.Combine(d.Name,name));
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(!string.IsNullOrEmpty(local))roots.Add(Path.Combine(local,"Programs"));
        return roots;
    }
    internal static void Search(List<string> paths,IEnumerable<string> roots,Func<bool> cancel){
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue=new Queue<Tuple<string,int>>();
        foreach(var root in roots){
            try{
                string dir=Path.GetFullPath(root);
                if(!Directory.Exists(dir))continue;
                SafePath.Tree(dir);
                if(seen.Add(dir))queue.Enqueue(Tuple.Create(dir,0));
            }catch(IOException){}catch(InvalidDataException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
        }
        var elapsed=Stopwatch.StartNew();
        int remaining=18000;
        while(queue.Count>0&&remaining-- > 0&&elapsed.ElapsedMilliseconds<8000&&!cancel()){
            var pair=queue.Dequeue();
            string dir=pair.Item1;
            try{
                if(dir.Length>3&&!Allowed(dir))continue;
                if(dir.Length>3&&App(dir)){
                    if(!paths.Contains(dir,StringComparer.OrdinalIgnoreCase))paths.Add(dir);
                    continue;
                }
                if(pair.Item2>=6)continue;
                foreach(string child in Directory.EnumerateDirectories(dir)){
                    if(seen.Count>=28000||elapsed.ElapsedMilliseconds>=8000||cancel())break;
                    if(seen.Add(child))queue.Enqueue(Tuple.Create(child,pair.Item2+1));
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
             catch(System.Security.SecurityException){}catch(NotSupportedException){}catch(ArgumentException){}
        }
    }
}
}