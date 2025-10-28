# RXV

## Context
Several years ago I built a *ReactiveValueSystem* which is designed to provide auto-lazy-updating of related values within a system. The idea is to enable developers to maintain many connected valueseasily and efficiently. For example, in complex, systemic game like Stellaris, there are countless numbers to pay attention to and it could be easy to introduce bugs when developing code to interact with the values.

It was prototype that works fine. I was fairly new and unexperienced, so it's rough execution of a good idea at best. For example, I just used Dictionary everywhere and considered it would be good enough to be "high performance".

Some years later, I decided to rebuild it with modern .NET tools I learned: Span, MemoryMarshal, ref struct, stackalloc, etc, basically building a system packed with an arena allocator. It's not a bad idea, certainly some progress was made, but somehow I dropped the project and moved on. It came back to my mind from time to time...

Yesterday I opened the old code on a whim and decided to let Claude build a stripped down version, it's alright, I had to give quite some specific instructions to optimize and improve it, and made some edits on my own, but the code is not bad for the speed.

This one is simpler than the original, instead of reinventing arena allocator with a GC language, we keeps stuff in ConcurrentDictionary now.

The cool part is you can define delegate (lambda) and expression as variable, that is, you can define formula like "DMG=BASE_DMG+ATK" and it will automatically resolves BASE_DMG and ATK to get DMG, as long as both are already defined.

It also supports commonmath functions, details are defined in `ExpressionCompilerCore.cs`.

Of course, this would be much slower than compiled code. Thanks to IL generation it's not tragedically bad, in current benchmarks `(BASE_DMG + ATK) * (1 + ATK_MOD) * (1 + CRIT_FLAG * (CRIT_MULT - 1))` cost `37.2756ns` while equivelent native code costs `0.269ns`.

Apparently this wouldn't be a good option for general computing, it's a very specific and niche tool. 

This enables some interesting use-cases, like scripting languages or dynamic formula mechanic like how some game does it.
