Kitap sayfası dönem sprite'ları (spec: docs/superpowers/specs/2026-12-09-period-art-pass-design.md).
Üret: `python -I -X utf8 tools/art/book-page/make_sprites.py` → Assets/Sprites/BookPage/*.png (beyaz mürekkep + alfa, belirlenimli; girdi yalnız projedeki SpecialElite ttf).
Unity'de: `Senzora/Kitap Sayfa Sanatı/Sprite'ları Kur` içe alma ayarlarını yapar, glyph_sheet'i g0..g15 diye dilimler ve Resources/BookPageArt'a bağlar.
