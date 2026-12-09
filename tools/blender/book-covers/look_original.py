import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from common import *
arm, book = load_book()
bpy.data.objects["DM_Page"].hide_render = True
render("original", [book])
