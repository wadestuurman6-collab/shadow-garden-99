"""Optional first-time setup of the local V31 translator on a new PC.
Run with 64-bit Python 3.12 for Windows installed in its default user folder.
This downloads open translation models and Python wheels. No lyrics are read.
"""
import hashlib
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import urllib.request
import zipfile

packages = {
    'fr_en-1_9': '3B3052FEE6BB1E8E8E632A26A723EB2A2C7710DFE73BA61FFD9B83E85D4F14C1',
    'it_en-1_0': 'D2DD23B8B702F612B8127F07C7A0391F5F2A8B93344E6DDC9DD93C81824E85CB',
    'de_en-1_3': 'BECC2B0011F8249FCB89BE9ECB75BA0D876B1FAB93C28EE6FF0420936897D637',
    'en_fr-1_9': '3A65ED83364F4E7B06E30F9DD823DB1934899ED3CE839E63F46DC7B09DC797B4',
    'en_es-1_0': 'D698D0EF87AD70D5D184B7FA6965905BF4368F09A2BB9FFB165A79BAC96AF0C4',
    'ja_en-1_1': '623E3477959A815EB0A5EF53E09079AE8F1F9D3BBCD230473BAF28C03FB83335',
    'ko_en-1_1': '6DA8F3DB6CA40F42B1875570A1C06856F6E17C7EF62845D85DE217BA548C1471',
    'es_en-1_9': 'C54DF2B62FCEAF54A3CE5D97DB6BF56EFD7940063329F6778F4212D2ACB370D4'
}
selected = {'metadata.json','README.md','bpe.model','sentencepiece.model','model/config.json',
            'model/shared_vocabulary.json','model/shared_vocabulary.txt','model/model.bin'}

def main():
    if sys.version_info[:2] != (3,12) or sys.maxsize<2**32 or sys.platform!='win32':
        raise SystemExit('Use the Windows x64 Python 3.12 interpreter.')
    root=Path.home()/'ShadowGardenKaraoke'
    dest=root/'Language31'
    if dest.exists():
        print("Existing language folder preserved. Testing the installed models.")
        subprocess.run([sys.executable,'-I','-S','-B','-X','utf8',str(Path(__file__).with_name('LanguageChecks.py'))],check=True)
        return
    root.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=root) as work:
        stage=Path(work)/'Language31'
        subprocess.run([sys.executable,'-m','pip','install','--only-binary=:all:','--target',str(stage/'libs'),
                        'ctranslate2==4.6.0','numpy==2.2.6','sentencepiece==0.2.1',
                        'setuptools==80.9.0','subword-nmt==0.3.8','tqdm==4.67.1'],check=True)
        for tag,digest in packages.items():
            print("Installing",tag,flush=True)
            tmp=Path(work)/(tag+'.zip')
            with urllib.request.urlopen(urllib.request.Request('https://argos-net.com/v1/translate-'+tag+'.argosmodel',headers={'User-Agent':'ShadowGarden/32'}),timeout=180) as response, tmp.open('wb') as out:
                shutil.copyfileobj(response,out)
            with tmp.open('rb') as check:
                if hashlib.file_digest(check,'sha256').hexdigest().upper()!=digest:
                    raise ValueError('Model changed. No packs installed.')
            with zipfile.ZipFile(tmp) as z:
                for entry in z.namelist():
                    tail=entry.partition('/')[2]
                    if tail not in selected: continue
                    file=stage/tag.split('-')[0]/tail
                    file.parent.mkdir(exist_ok=True,parents=True)
                    with z.open(entry) as src,file.open('xb') as out:shutil.copyfileobj(src,out)
        stage.rename(dest)
    print("Installed",dest)
    subprocess.run([sys.executable,'-I','-S','-B','-X','utf8',str(Path(__file__).with_name('LanguageChecks.py'))],check=True)

if __name__=='__main__':main()
