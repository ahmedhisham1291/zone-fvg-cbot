"""Paths of the gold search of 29 November 2026. The price data is not in the repository.

EXPORTBARS_DIR  folder with the ExportBars files of research/ExportBars (default research/search/data)
GOLD_CACHE      folder for the one-minute cache (default research/search/cache)
GOLD_RESULTS    folder for results (default results/ beside this file)
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SEARCH = os.path.normpath(os.path.join(HERE, "..", "search"))
for _p in (SEARCH, HERE):
    if _p not in sys.path:
        sys.path.insert(0, _p)
from lib import data  # noqa: E402

data.RAW = os.environ.get("EXPORTBARS_DIR", data.RAW)
data.CACHE = os.environ.get("GOLD_CACHE", data.CACHE)
RAW, CACHE = data.RAW, data.CACHE
RESULTS = os.environ.get("GOLD_RESULTS", os.path.join(HERE, "results"))
os.makedirs(RESULTS, exist_ok=True)
