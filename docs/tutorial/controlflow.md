# Control Flow

Acai supports readable conditional blocks and loops.

## `if` and `else if`

```acai
set x to 5
if x < 3 then
    show "x is less than 3"
else if x == 5 then
    show "x equals five"
else
    show "x is something else"
end
```

## `repeat` loops

```acai
set count to 0
repeat until count == 3 then
    set count = count + 1
    show "Loop {count}"
end
```

A repeat loop can use `repeat while` or `repeat until`.

## `for` loops

```acai
for i from 1 to 5 then
    show "Number {i}"
end
```

Use `step` to change an increment:

```acai
for i from 5 to 1 step -1 then
    show i
end
```

Use `continue` or `stop` inside loops when needed.

## Navigation

- [Input / Output](inputoutput.md)
- [Variables and Data](datastructure.md)
