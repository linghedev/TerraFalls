"""Negative tests use private copies of the shipped textures. No tML process needed."""
import shutil
import sys
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from check_content import SOURCE, images


class RejectedArtwork(unittest.TestCase):
    def setUp(self):
        scratch = TemporaryDirectory()
        self.addCleanup(scratch.cleanup)
        self.base = Path(scratch.name)
        for src in SOURCE.rglob("*.png"):
            rel = src.relative_to(SOURCE)
            if {"bin","obj"} & set(rel.parts):
                continue
            target = self.base / rel
            target.parent.mkdir(exist_ok=True, parents=True)
            shutil.copyfile(src, target)

    def test_missing_weapon_cannot_hide_behind_an_extra_file(self):
        old = self.base/"Assets/Arsenal/Items/W108.png"
        old.rename(old.with_name("W208.png"))
        with self.assertRaisesRegex(SystemExit, "Missing or unexpected equipment"):
            images(self.base)

    def test_missing_piece(self):
        (self.base/"Assets/Arsenal/Pieces/A33_2.png").unlink()
        with self.assertRaisesRegex(SystemExit,"A33_2"):
            images(self.base)

    def test_fractional_pixel(self):
        path = self.base/"Assets/Arsenal/Items/W003.png"
        art = Image.open(path).convert("RGBA")
        art.putpixel((0,0),(255,255,255,128))
        art.save(path)
        with self.assertRaisesRegex(SystemExit, "mixed pixel"):
            images(self.base)

    def test_blank_armor_layer(self):
        path = self.base/"Assets/Arsenal/Regalia.png"
        art = Image.open(path).convert("RGBA")
        art.paste((0,0,0,0),(48*6,56*22,48*7,56*23))
        art.save(path)
        with self.assertRaisesRegex(SystemExit,"Empty armor part"):
            images(self.base)

    def test_short_sheet(self):
        path = self.base/"Assets/Apparitions/Refraction.png"
        art = Image.open(path).convert("RGBA")
        art.crop((0,0,art.width,art.height-16)).save(path)
        with self.assertRaisesRegex(SystemExit,"Unexpected frame size"):
            images(self.base)

    def test_repeated_pose(self):
        path = self.base/"Assets/Apparitions/VelvetCantor.png"
        art = Image.open(path).convert("RGBA")
        art.paste(art.crop((0,0,160,160)),(0,160))
        art.save(path)
        with self.assertRaisesRegex(SystemExit,"Duplicate boss pose"):
            images(self.base)

    def test_light_must_be_inside_the_body(self):
        path = self.base/"Assets/Apparitions/Broodheart_Light.png"
        art = Image.open(path).convert("RGBA")
        art.paste((255,180,0,255),(0,0,2,2))
        art.save(path)
        with self.assertRaisesRegex(SystemExit,"Light outside sprite"):
            images(self.base)


if __name__ == "__main__":
    unittest.main()
