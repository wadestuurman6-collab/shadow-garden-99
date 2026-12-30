"""Small offline line translator. The request uses standard input, never a URL."""
import json
import html
import re
import sys
from pathlib import Path
import warnings

home = Path.home() / 'ShadowGardenKaraoke' / 'Language31'
sys.path.insert(0,str(home/'libs'))
warnings.filterwarnings("ignore", message="pkg_resources is deprecated.*")
import ctranslate2
import sentencepiece

def translate(pair, lines):
    if pair not in ('ja_en','ko_en','en_es','es_en','fr_en','de_en','it_en','en_fr'):
        raise ValueError("No such language pair")
    folder=home/pair
    if not isinstance(lines,list) or len(lines)>1600:
        raise ValueError("Too many lines")
    if (folder/'bpe.model').is_file():
        from subword_nmt.apply_bpe import BPE
        with (folder/'bpe.model').open(encoding='utf8') as stream:
            tokenizer=BPE(stream)
        def encode(x):
            return tokenizer.process_line(re.sub(r'([,.;¿?¡!])',r' \1 ',x)).split()
        def decode(units):
            return re.sub(r'\s+([,.?!;])',r'\1',' '.join(units).replace('@@ ','')).strip()
    else:
        tokenizer=sentencepiece.SentencePieceProcessor(model_file=str(folder/'sentencepiece.model'))
        encode=lambda s:tokenizer.encode(s,out_type=str)
        decode=lambda units:tokenizer.decode(units).strip()
    model=ctranslate2.Translator(str(folder/'model'),device='cpu',compute_type='int8',intra_threads=3,inter_threads=1)
    # Very short standalone Japanese expressions have poor model context.
    # Reserve this glossary for whole lines and keep the original punctuation.
    cache={'':''}
    if pair=='ja_en':
        phrases={'こんにちは':'Hello','さようなら':'Goodbye','ありがとう':'Thank you',
                 'ありがとうございます':'Thank you','どうもありがとう':'Thank you very much',
                 'おはよう':'Good morning','おはようございます':'Good morning',
                 'おやすみ':'Good night','おやすみなさい':'Good night','こんばんは':'Good evening',
                 'ごめん':'Sorry','ごめんなさい':'I am sorry','ただいま':"I'm home",
                 'おかえり':'Welcome home','またね':'See you','はい':'Yes','いいえ':'No',
                 '大丈夫':'All right','おめでとう':'Congratulations','また明日':'See you tomorrow'}
        for line in lines:
            s=line.strip()
            raw=s.rstrip('！。？!?…')
            if raw in phrases:
                suffix=s[len(raw):].translate(str.maketrans('！。？','!.?'))
                cache[s]=phrases[raw]+suffix
    for i in range(0,len(lines),6):
        batch=[s.strip()[:512] for s in lines[i:i+6]]
        todo=list(dict.fromkeys(s for s in batch if s not in cache))
        if todo:
            result=model.translate_batch([encode(s) for s in todo],beam_size=2,max_input_length=160,max_decoding_length=180,repetition_penalty=1.08)
            for s,r in zip(todo,result):
                translation=html.unescape(decode(r.hypotheses[0])).replace('▁',' ')
                translation=re.sub(r"\s+(['’](?:s|t|re|ve|ll|m|d))\b",r"\1",translation,flags=re.I)
                cache[s]=s if not translation or '⁇' in translation or '<unk>' in translation else translation
        yield [cache[s] for s in batch]

if __name__=='__main__':
    for group in translate(sys.argv[1],json.loads(sys.stdin.buffer.readline().decode('utf-8-sig'))):
        print(json.dumps(group,ensure_ascii=True),flush=True)

