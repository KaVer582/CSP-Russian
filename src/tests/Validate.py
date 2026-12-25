"""Independent, read-only validator. Python 3.10+ standard library, optional for development."""
from pathlib import Path
from struct import unpack_from
import hashlib, re, sys
def sha(data):
    return hashlib.sha256(data).hexdigest()
def decode(data):
    def records(pos, end, parents=()):
        count, = unpack_from('>I', data, pos)
        cursor = pos + 4 + 12 * count
        assert cursor <= end and count < 100000
        seen = set()
        for i in range(count):
            key, off, size = unpack_from('>III', data, pos+4+i*12)
            assert off == cursor and size > 0 and off+size <= end and key not in seen
            seen.add(key)
            loc = parents + (key,)
            if loc[0] == 1 and len(loc) < 4:
                yield from records(off, off+size, loc)
            elif loc[0] == 1 and loc[2] == 1:
                assert size == 4 + unpack_from('>I', data, off)[0]
                yield loc, data[off+4:off+size].decode('utf-8', 'strict')
            else:
                yield loc, data[off:off+size]
            cursor += size
        assert cursor == end
    return list(records(0,len(data)))

def profile(file, version):
    blocks = file.read_text('utf-8').split('\nCSPRU3\t')
    assert len(blocks)==4
    lines = (blocks[0] if version=='5.0.0.0' else 'CSPRU3\t'+blocks[{'5.1.2.0':1,'5.1.5.0':2,'5.2.1.0':3}[version]]).splitlines()
    assert lines[0].split('\t')[:3] == ['CSPRU3',version,'1.2']
    table = {}
    for line in lines[1:]:
        if not line: continue
        row = line.split('\t')
        if row[0] == 'F':
            _, name, en, ru, local, first, count, previous = row
            assert name not in table and re.fullmatch('[a-fA-F0-9-]{36}',name)
            entries = {}
            table[name] = (en,ru,local,first,int(count),entries)
        elif row[0]=='H': continue
        else:
            assert row[0] == 'T'
            k = (1,int(row[1]),1,int(row[2]))
            assert k not in entries
            entries[k] = re.sub(r'\\([\\trn])',lambda m:{'\\':'\\','t':'\t','r':'\r','n':'\n'}[m[1]],row[3])
    return table

def verify(src, out, version='5.0.0.0'):
    assert version in ('5.0.0.0','5.1.2.0','5.1.5.0','5.2.1.0')
    assert __debug__, "Do not run with -O"
    entries = profile(Path(__file__).resolve().parents[1]/'profile.tsv', version)
    assert len(entries)==39
    fields=re.compile(r'(?:\^\d+)?%(?:%|(?:\d+\$)?[0+\-#]*\d*(?:\.\d+)?[diuflsxXg])?|\^\d+|\r\n|[\t\n\r\[\]&\\|]|[・•※★☆◎○●×→←↑↓■▶▷▼△□]|\b(?:Alt|Ctrl|Shift|F\d{1,2}|Esc|Backspace|Command(?=\s*\+))\b')
    raw = texts = changed = files = 0
    labels = {}
    for name,(en,ru,local,first,n,rows) in entries.items():
        a = (src/name).read_bytes()
        b = (out/name).read_bytes()
        assert sha(a)==en and sha(b)==ru and n==len(rows)
        files += int(n > 0)
        hits = 0
        for (k,s),(j,r) in zip(decode(a),decode(b),strict=True):
            assert k==j and type(s)==type(r)
            if isinstance(s,bytes):
                assert s==r
                raw += 1
                continue
            texts += 1
            if s==r:
                assert k not in rows
                continue
            assert rows[k]==r
            hits += 1
            assert fields.findall(s)==fields.findall(r),(name,k,s,r)
            assert not re.search(r'[\x00-\x08\x0b\x0c\x0e-\x1f\ufffd]',r)
            assert re.search('[а-яёА-ЯЁ]',r)
            assert not re.search(r'https?://|\.icc$|\.icm$|\.exe\b|\.dll\b|\.todb\b|^\.\:|^\w:\\|^en(-us)?$|^eng$|^Tahoma$|activation|licens|serial number|password|authentication',s,re.I), (name,k)
            assert not (name.startswith('742D') and k[1]==({'5.0.0.0':502,'5.2.1.0':518}.get(version,506)))
            labels.setdefault(s.strip(),set()).add(r.strip())
        assert hits==n
        changed += hits
    if version=='5.0.0.0': assert (texts,changed,raw,files)==(20156,15286,666,26)
    elif version=='5.1.2.0': assert (texts,changed,raw,files)==(20489,15577,676,26)
    elif version=='5.2.1.0': assert (texts,changed,raw,files)==(20788,15860,678,26)
    else: assert (texts,changed,raw,files)==(20496,15583,676,26)
    for k,v in {'India ink':'Тушь','Thick paint':'Густая краска','Switch to eyedropper automatically':'Автоматически переключаться на пипетку','Timelapse':'Таймлапс','Start recording timelapse':'Начать запись таймлапса','Exposure sheet':'Экспозиционный лист'}.items():
        if k in labels: assert labels[k]=={v},(k,labels[k])
    for k,values in labels.items():
        if 'timelapse' in k.lower(): assert all('таймлай' not in val.lower() for val in values)
    if version=='5.2.1.0':
        assert labels['Normal map']=={'Карта нормалей'} and labels['Add font from files']=={'Добавить шрифт из файла'}
    if version in ('5.1.5.0','5.2.1.0'):
        assert labels['Copy storage usage']=={'Скопировать данные о занятом месте'}
    for k,v in {'File':'Файл','Edit':'Правка','Layer':'Слой','Animation':'Анимация','Select':'Выделение','View':'Вид','Filter':'Фильтр','Window':'Окно','Help':'Справка','Brush Size':'Размер кисти','Brush density':'Плотность кисти','Pen pressure':'Нажим пера','Stabilization':'Стабилизация','Close gap':'Закрыть зазоры','Layer Mask':'Маска слоя','Change Canvas Size':'Изменить размер холста','New Raster Layer':'Новый растровый слой','Opacity':'Непрозрачность','Save as':'Сохранить как','Preferences':'Настройки','Timeline':'Шкала времени','Eraser':'Ластик','Pen':'Перо','Fill':'Заливка','Lasso':'Лассо'}.items():
        assert v in labels[k],(k,labels[k])
    print("PASS 39 files,",texts,"text fields,",changed,"changes,",raw,"binary blocks preserved, UI terminology checked")

if __name__ == '__main__':
    verify(Path(sys.argv[1]),Path(sys.argv[2]),*sys.argv[3:])