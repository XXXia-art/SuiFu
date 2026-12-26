"""Read back the exact files delivered by SuiFu. No fixtures are modified."""
from pathlib import Path
from PIL import Image
from io import BytesIO
media=Path(__file__).resolve().parents[1]/'web'/'media'
def verify(files,original='聊天记录.png',marked=True,check_assets=True):
    name,data=files[0]
    assert name.startswith('01_聊天记录.')
    source=Path(original)
    if not source.is_file():source=media/original
    if not marked:
        assert data==source.read_bytes()
    else:
        with Image.open(source) as old, Image.open(BytesIO(data)) as new:
            assert new.format=='PNG' and new.width>old.width and new.height>=old.height,(old.size,new.size)
            old=old.convert('RGBA')
            a,b=old.tobytes(),new.convert('RGBA').tobytes()
            stride=new.width*4
            for y in range(old.height):
                assert a[y*old.width*4:(y+1)*old.width*4]==b[stride*y:stride*y+old.width*4],('changed row',y)
            assert len(set(b[stride*y+4*old.width:stride*(y+1)] for y in range(old.height)))>12
    for i,(name,data) in enumerate(files[1:],2):
        assert name.startswith('%02d_'%i)
        if check_assets:
            assert data==(media/name[3:]).read_bytes(),name
