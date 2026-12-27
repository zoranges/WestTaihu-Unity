"""Subset the OFL Noto Sans SC font to all shipped interface and place strings."""
import pathlib,sys,re
from fontTools.ttLib import TTFont
from fontTools import subset
from fontTools.varLib.instancer import instantiateVariableFont
root=pathlib.Path(__file__).resolve().parents[1]
src=pathlib.Path(sys.argv[1] if len(sys.argv)>1 else "C:/Windows/Fonts/NotoSansSC-VF.ttf")
assets=root/"Assets"
text=(assets/"Campus/places.json").read_text(encoding='utf8')
for p in (assets/"Scripts").glob("*.cs"):
    text+=''.join(re.findall(r'"(.*?)"',p.read_text(encoding='utf8')))
chars={ord(c) for c in text if ord(c)>=32}|set(range(32,127))
font=TTFont(src)
assert 'Open Font License' in font['name'].getDebugName(13)
assert not chars-set(font.getBestCmap())
# Offline chat and nicknames, including uncommon names. Preserve fallback glyphs.
chars |= set(range(0x4E00, 0xA000)) & set(font.getBestCmap())
sub=subset.Subsetter()
sub.populate(unicodes=chars)
sub.subset(font)
instantiateVariableFont(font,{'wght':550},inplace=True)
for id,value in [(1,'WestTaihu UI'),(2,'Regular'),(4,'WestTaihu UI Regular'),(6,'WestTaihuUI-Regular')]:
    font['name'].setName(value,id,3,1,1033)
font.save(assets/'Campus/CampusUI.ttf')
print('Font coverage:',len(chars),'characters')

