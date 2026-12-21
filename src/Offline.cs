using System;
using System.IO;
using System.IO.Compression;
using System.Threading;

namespace Qingzhou {
    internal static partial class Setup {
        static void UnpackOffline(string stage,string[] names,Action<int,string> report,CancellationToken token){
            using(var source=Resource("Components.zip"))
            using(var zip=new ZipArchive(source,ZipArchiveMode.Read))
            using(var checks=new StreamReader(Resource("Components.sha256"))){
                byte[] buffer=new byte[131072];
                if(zip.Entries.Count!=names.Length)throw new InvalidDataException("内置文件清单不完整。");
                for(int i=0;i<names.Length;i++){
                    token.ThrowIfCancellationRequested();
                    string name=names[i],path=Path.Combine(stage,name);
                    var entry=zip.GetEntry(name);
                    if(entry==null || entry.Length<=0 || entry.Length>256L*1024*1024)
                        throw new InvalidDataException("内置文件不可用  ·  "+name);
                    report(1+92*i/names.Length,"正在解压  ·  "+name);
                    using(var input=entry.Open())
                    using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        int n;
                        while((n=input.Read(buffer,0,buffer.Length))>0){
                            token.ThrowIfCancellationRequested();
                            if(output.Position+n>entry.Length)throw new InvalidDataException("解压长度异常。");
                            output.Write(buffer,0,n);
                        }
                    }
                    report(1+(92*i+70)/names.Length,"正在校验  ·  "+name);
                    if(checks.ReadLine()!=Digest(path)+"  "+name)
                        throw new InvalidDataException("内置文件 SHA-256 校验失败  ·  "+name);
                }
            }
        }
    }
}
