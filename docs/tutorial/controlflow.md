# Control Flow

Acai supports readable conditional blocks and loops.

## `if` and `else if`

```acai
set x to 5
if x < 3
    show "x is less than 3"
else if x == 5
    show "x equals five"
else
    show "x is something else"
```

## `repeat` loops

```acai
set count to 0
repeat until count == 3
    set count = count + 1
    show "Loop {count}"
```

A repeat loop can use `repeat while` or `repeat until`.

## `for` loops

```acai
for i from 1 to 5
    show "Number {i}"
```

Use `step` to change an increment:

```acai
for i from 5 to 1 step -1
    show i
```

Use `continue` or `stop` inside loops when needed.

## Navigation

- [Input / Output](inputoutput.md)
- [Variables and Data](datastructure.md)
