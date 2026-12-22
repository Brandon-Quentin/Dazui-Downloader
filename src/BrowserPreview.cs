using System;
using System.IO;
using System.IO.Pipes;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Security.AccessControl;

namespace Qingzhou {
    // Chromium native messaging and our local pipe both use 32-bit LE length-prefixed UTF-8.
    internal static class BrowserPreview {
        const int Limit=740000;
        static readonly string Name="DazuiPreview."+WindowsIdentity.GetCurrent().User.Value+"."+Process.GetCurrentProcess().SessionId;
        [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(IntPtr pipe,out int pid);
        [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(IntPtr pipe,out int pid);
        static bool Peer(PipeStream pipe,bool client,string file){
            int id;
            IntPtr h=pipe.SafePipeHandle.DangerousGetHandle();
            if(!(client?GetNamedPipeClientProcessId(h,out id):GetNamedPipeServerProcessId(h,out id)))return false;
            using(var p=Process.GetProcessById(id))
                return string.Equals(p.MainModule.FileName,Path.GetFullPath(file),StringComparison.OrdinalIgnoreCase);
        }
        static byte[] Frame(string text){
            var data=Encoding.UTF8.GetBytes(text);
            return BitConverter.GetBytes(data.Length).Concat(data).ToArray();
        }
        static async Task<byte[]> Read(Stream stream,int max){
            var head=new byte[4];
            await Fill(stream,head).ConfigureAwait(false);
            int size=BitConverter.ToInt32(head,0);
            if(size<=0 || size>max)throw new InvalidDataException();
            var bytes=new byte[size];
            await Fill(stream,bytes).ConfigureAwait(false);
            return bytes;
        }
        static async Task Fill(Stream s,byte[] data){
            for(int at=0;at<data.Length;){
                int n=await s.ReadAsync(data,at,data.Length-at).ConfigureAwait(false);
                if(n==0)throw new EndOfStreamException();
                at+=n;
            }
        }
#if BRIDGE
        static volatile NamedPipeClientStream current;
        static readonly Stream output=Console.OpenStandardOutput();
        static void Send(string text){
            var buf=Frame(text);output.Write(buf,0,buf.Length);output.Flush();
        }
        static int Main(string[] args){
            if(args.Length==0 || args[0]!="chrome-extension://cgnalddpngkmbhnjoaomaikeekcbldfe/")return 1;
            var app=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","大嘴下载器.exe");
            Task.Run(async ()=>{
                while(true){
                    try{
                        using(var pipe=new NamedPipeClientStream(".",Name,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)){
                            pipe.Connect(900);
                            if(!Peer(pipe,false,app))return;
                            current=pipe;
                            Send("{\"connected\":true}");
                            while(true)Send(Encoding.UTF8.GetString(await Read(pipe,512)));
                        }
                    }catch(Exception){ }
                    finally{
                        if(current!=null){current=null;Send("{\"connected\":false}");}
                    }
                    await Task.Delay(500);
                }
            });
            try{
                using(var input=Console.OpenStandardInput()){
                    while(true){
                        var data=Read(input,Limit).GetAwaiter().GetResult();
                        var pipe=current;
                        if(pipe==null)continue;
                        try{
                            pipe.Write(BitConverter.GetBytes(data.Length),0,4);
                            pipe.Write(data,0,data.Length);
                        }catch(IOException){}catch(ObjectDisposedException){}
                    }
                }
            }catch(Exception){return 0;}
        }
#else
        static readonly string helper=Path.Combine(Files.Home,"浏览器扩展","DazuiPreview.exe");
        static readonly HashSet<NamedPipeServerStream> peers=new HashSet<NamedPipeServerStream>();
        static readonly Dictionary<string,Pending> pending=new Dictionary<string,Pending>();
        static CancellationTokenSource listening;
        sealed class Pending {
            public IProgress<string> Title;
            public int Left;
            public readonly TaskCompletionSource<byte[]> Result=new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            public readonly TaskCompletionSource<bool> Started=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        // Only the matching helper in this installation may receive a video key.
        internal static void Enable(bool value){
            if(!value){
                listening?.Cancel();listening?.Dispose();listening=null;
                foreach(var p in pending.Values)p.Result.TrySetResult(null);
                return;
            }
            if(listening!=null || !File.Exists(helper))return;
            listening=new CancellationTokenSource();
            Accept(listening.Token);
        }
        static async void Accept(CancellationToken token){
            while(!token.IsCancellationRequested){
                NamedPipeServerStream pipe=null;
                try{
                    var acl=new PipeSecurity();
                    acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
                    acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
                    pipe=new NamedPipeServerStream(Name,PipeDirection.InOut,8,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,acl);
                    using(token.Register(pipe.Dispose))await pipe.WaitForConnectionAsync();
                    if(!token.IsCancellationRequested && Peer(pipe,true,helper)){Receive(pipe,token);pipe=null;}
                }catch(Exception){if(!token.IsCancellationRequested)await Task.Delay(1000);}
                finally{pipe?.Dispose();}
            }
        }
        static async void Receive(NamedPipeServerStream pipe,CancellationToken token){
            peers.Add(pipe);
            try{
                using(token.Register(pipe.Dispose)){
                    while(!token.IsCancellationRequested){
                        var data=await Read(pipe,Limit);
                        var message=Files.Json().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(data));
                        if(!message.TryGetValue("id",out var id) || !(id is string key) || !pending.TryGetValue(key,out var p))continue;
                        if(message.TryGetValue("title",out var title) && title is string text && text.Length>0 && text.Length<=500){
                            p.Title.Report(Regex.Replace(text,@"[\p{Cc}\s]+"," ").Trim());
                            p.Started.TrySetResult(true);
                        }
                        if(message.TryGetValue("jpg",out var jpg) && jpg is string b64){
                            var bytes=Convert.FromBase64String(b64);
                            if(bytes.Length>128 && bytes[0]==255 && bytes[1]==216 && bytes[2]==255)
                                p.Result.TrySetResult(bytes);
                        }
                        if(message.TryGetValue("done",out var done) && true.Equals(done) && --p.Left<=0)p.Result.TrySetResult(null);
                    }
                }
            }catch(Exception){ /* The browser can close or reload the extension at any time. */ }
            finally{peers.Remove(pipe);pipe.Dispose();}
        }
        internal static async Task<byte[]> Lookup(string url,IProgress<string> title,CancellationToken token){
            if(peers.Count==0 || listening==null)return null;
            string key=History.Key(url);
            if(!Regex.IsMatch(key,@"^pornhub:[\w-]{6,32}$"))return null;
            string id=Guid.NewGuid().ToString("N");
            var p=new Pending{Title=title,Left=peers.Count};
            pending.Add(id,p);
            try{
                var frame=Frame(Files.Json().Serialize(new {id,key=key.Substring(8)}));
                foreach(var pipe in peers.ToArray())SendQuery(pipe,frame);
                var answer=p.Result.Task;
                await Task.WhenAny(answer,p.Started.Task,Task.Delay(165,token));
                if(p.Started.Task.IsCompleted && !answer.IsCompleted)
                    await Task.WhenAny(answer,Task.Delay(1600,token));
                return answer.IsCompleted && !token.IsCancellationRequested?answer.Result:null;
            }finally{pending.Remove(id);}
        }
        static async void SendQuery(NamedPipeServerStream pipe,byte[] frame){
            try{await pipe.WriteAsync(frame,0,frame.Length);}catch(Exception){pipe.Dispose();}
        }
#endif
    }
}
