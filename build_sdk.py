"""Build the net48 x64 desktop app using a locally installed .NET SDK.
This script does not download or install compilers or system packages."""
from pathlib import Path as P
import subprocess,sys,os,shutil,argparse
here=P(__file__).resolve().parent
os.chdir(here)
def run(*args):subprocess.run([str(x) for x in args],check=True)
parser=argparse.ArgumentParser()
parser.add_argument('--nuget-root',default=str(P(os.environ.get('NUGET_PACKAGES',P.home()/'.nuget/packages'))))
a=parser.parse_args()
cache=P(a.nuget_root).resolve()
net=cache/'microsoft.netframework.referenceassemblies.net48/1.0.3/build/.NETFramework/v4.8'
wv=cache/'microsoft.web.webview2/1.0.3537.50'
if not (net/'mscorlib.dll').exists() or not (wv/'lib/net462/Microsoft.Web.WebView2.Core.dll').exists():
 run('dotnet','restore','build/Dependencies.csproj','--packages',cache)
sdklist=subprocess.check_output(['dotnet','--list-sdks'],text=True).splitlines()
versions=[v for v in sdklist if v.startswith('8.')]
if not versions:raise SystemExit('Requires .NET SDK 8.x')
v,root=versions[-1].split(' [')
compiler=P(root.rstrip(']'))/v/'Roslyn/bincore/csc.dll'
out=here/'build/bin'
out.mkdir(exist_ok=True,parents=True)
run(sys.executable,'build/icon.py')
run(sys.executable,'web/build.py')
run(sys.executable,'build/checkdrop.py')
libs='mscorlib System System.Core System.Drawing System.Windows.Forms System.Xml System.Web.Extensions System.Runtime.Serialization WindowsBase UIAutomationClient UIAutomationTypes Accessibility System.Net.Http'.split()
mrefs=['-r:'+str(net/(s+'.dll')) for s in libs]
managed=[wv/('lib/net462/Microsoft.Web.WebView2.'+kind+'.dll') for kind in ['Core','WinForms']]
run('dotnet',compiler,'-nologo','-optimize+','-platform:x64','-langversion:7.3','-noconfig','-nostdlib+','-utf8output','-deterministic+','-warn:4','-target:winexe','-out:build/bin/SuiFu.exe','-win32manifest:source/app.manifest','-win32icon:build/logo.ico','-resource:build/app.html,Page',*mrefs,*['-r:'+str(lib) for lib in managed],*sorted(P('source').glob('*.cs')))
for path in [*managed,wv/'runtimes/win-x64/native/WebView2Loader.dll']:shutil.copyfile(path,out/path.name)
for doc in ['NOTICE.txt','LICENSE.txt']:shutil.copyfile(wv/doc,out/('WebView2-'+doc))
print('Built',out)
