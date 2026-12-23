# Contributing

The most useful thing is a monitor for which the answer is wrong. Open an issue with the text of "Copy as text" and what the real reason was.

- `src/Edid.cs` reads what the monitor says
- `src/Diagnosis.cs` finds the reason. It knows nothing about Windows and is easy to test
- `src/Displays.cs` asks Windows
- `src/App.cs` is the window

The code has to compile with the C# 5 compiler of Windows, so there is no `$""` and no `?.`. Please add a case to `tests/Tests.cs` for a new rule. `ci.yml` has the commands for the tests.
