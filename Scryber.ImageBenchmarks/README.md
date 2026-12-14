# Scryber.ImageBenchmarks

End-to-end image benchmark for the TFM fork: renders one A4 document per image in the
TFM.Imaging benchmark corpus and reports the median render time and the PDF size. It exists to
compare the ImageSharp based imaging with the TFM.Imaging based imaging on the same machine.

```powershell
# The corpus comes from the TFM.Imaging repo: python benchmarks/corpus/generate_corpus.py
dotnet run -c Release --project Scryber.ImageBenchmarks -- ..\TFM.Imaging\benchmarks\corpus\out results.md 10
```

Each render gets its own copy of the image under a unique name, because Scryber caches decoded
images process-wide by path. A PDF too small to hold the image fails the row, because Scryber
leaves out an image it cannot load rather than throwing. Not part of the solution or CI.
