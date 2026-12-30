import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from Translate import translate
examples={'fr_en':('Le ciel est bleu.','blue'),'it_en':('Il cielo è blu.','blue'),'de_en':('Der Himmel ist blau.','blue'),'en_fr':('The sky is blue.','bleu'),'en_es':('The sky is blue.','azul'),'es_en':('Buenos días.','morning'),'ja_en':('私は音楽が好きです。','music'),'ko_en':('오늘은 월요일입니다.','Monday')}
for key,(sample,term) in examples.items():
    output=list(translate(key,[sample,'',sample]))[0]
    assert term in output[0] and output[0]!=sample and output[1]=='' and output[2]==output[0],output
    print('PASS',key,sample,output[0])
assert list(translate("ja_en",["おはようございます。","ありがとう！"]))==[["Good morning.","Thank you!"]]
print("PASS Japanese short-expression glossary and punctuation")

