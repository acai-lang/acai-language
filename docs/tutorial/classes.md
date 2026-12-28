# Classes

Classes bundle constructor parameters and setup code.

## Define a class

```acai
make class Person (name, age = 0) then
    set self.name to name
    set self.age to age
    show "Created {self.name} age {self.age}"
end
```

## Create an instance

```acai
set person to call Person("John", 28)
show person.name
show person.age
```

Use `self` inside class setup code to access the instance.

![Class Overview](../images/class-overview.png)

## Navigation

- [Variables and Data](datastructure.md)
- [Errors and Debugging](errors.md)
