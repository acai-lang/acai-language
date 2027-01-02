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

## For-each loops

Use `for item in values` to visit each item in a list, each key in a dictionary, or each character in a string:

```acai
set names to ["Ada", "Grace", "Margaret"]
for name in names
    show "Hello {name}"
```

## Logical conditions

Combine comparisons with `and` and `or`, or negate a condition with `not`:

```acai
set age to 20
if age >= 18 and not (age == 21)
    show "Eligible"
```

Comparisons bind more tightly than `not`; `and` binds more tightly than `or`.

## Handling errors

Use indented `try`, optional `catch` (with an optional variable holding the error message), and optional `finally` blocks:

```acai
try
    set quotient to 10 / 0
catch problem
    show "Could not calculate: {problem}"
finally
    show "Calculation finished"
```

The `finally` block runs whether the try body succeeds, raises an error, or leaves through a loop/function control statement. A caught error variable is a string containing the error message.

## Navigation

- [Input / Output](inputoutput.md)
- [Variables and Data](datastructure.md)
- [Errors and Debugging](errors.md)
