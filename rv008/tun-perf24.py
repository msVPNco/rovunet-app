"""Instrument the frozen Preview20 source only for the isolated CI benchmark."""
import hashlib, sys
from pathlib import Path
root=Path(sys.argv[1]).resolve()
def edit(path, digest, replacements):
    p=root/path
    b=p.read_bytes()
    if hashlib.sha256(b).hexdigest()!=digest:
        raise SystemExit("Unexpected Preview20 source: "+path)
    for old,new in replacements:
        if b.count(old)!=1:
            raise SystemExit("Missing/ambiguous fixture anchor: "+path)
        b=b.replace(old,new,1)
    p.write_bytes(b)
edit("src/Rovunet.Platform/TunTrafficProbe.cs",
     "6dd6dbba736987b6e21f33fc0c89bc8b60e703c5a73eabff4c7552f8cfea13dc",
     [(b"    static async ValueTask<Stream> Connect(",b"    public static async ValueTask<Stream> Connect(")])
edit("src/Rovunet.Desktop/MainWindow.cs",
     "1effa3b7bd6704777f359ed02adbcef934222d9826dad9dce0a5a7e5ceb0e223",
     [(b"        tunSession=await NetworkTunClient.Start(",
       b"        if(fixtureMode && networkFixtureMode && beforeTunPerformance24!=null) await beforeTunPerformance24(result);\r\n        tunSession=await NetworkTunClient.Start(")])
edit("src/Rovunet.Desktop/UiFreeTun11Smoke.cs",
     "fc18fee08b9c48a34578746995584060b2164acc07bb856f094bb3cde4fc6c07",
     [(b"var rows=new List<object>();bool all=true;",b"var rows=new List<object>();bool all=true;var performance=new List<TunPerfCase24>();"),
      (b'                await Run(Connect);',b'''                var perf=new TunPerfCase24(test.Item1,test.Item2);
                performance.Add(perf);
                beforeTunPerformance24=async reply=>{
                    for(int i=0;i<2;i++) perf.Samples.Add(await MeasureTun24("socks-before",reply.SocksPort));
                };
                await Run(Connect);'''),
      (b'                if(tunSession?.IsActive==true){',b'''                beforeTunPerformance24=null;
                if(tunSession?.IsActive==true){
                    for(int i=0;i<2;i++){
                        perf.Samples.Add(await MeasureTun24("socks-during",state.SocksPort));
                        perf.Samples.Add(await MeasureTun24("tun",state.SocksPort));
                    }'''),
      (b'            finally{\n                try{await Run(Disconnect);',b'            finally{\n                beforeTunPerformance24=null;\n                try{await Run(Disconnect);'),
      (b'            File.WriteAllText(report,',b'''            File.WriteAllText(report+".performance.json",JsonSerializer.Serialize(new{schema=1,expectedBytes=TunPerfBytes24,minimumBaselineMbps=1.0,minimumRelativeRate=0.5,cases=performance,passed=performance.Count==4&&performance.All(c=>c.Passed)},new JsonSerializerOptions{WriteIndented=true}));
            File.WriteAllText(report,''')])
p=root/"src/Rovunet.Desktop/UiTunPerformance24.cs"
if p.exists(): raise SystemExit("Fixture already exists")
p.write_bytes(Path(__file__).with_name("UiTunPerformance24.cs").read_bytes())
print("Preview20 benchmark fixture overlay verified")
