# 02: Weight value type

**What to build:** a `Weight` value that the engine and later the API use for every weight and one-rep max. It compares, adds, subtracts and scales like a number, prints as `62,5 kg` in Lithuanian or `62.5 kg` in English (or in pounds), and parses text such as `62,5 kg`. Tested at the Weight seam.

**Blocked by:** 01 (Skeleton).

**Status:** done

**Branch:** before any change, create `weight-value-type` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] `readonly struct` of decimal kilograms; never negative (construction or an operator result below 0 throws `ArgumentOutOfRangeException`); no 500 kg cap; `default` is 0 kg.
- [x] Hand-written `IEquatable<Weight>`: `Equals(Weight)`, `Equals(object?)` with a type pattern, `GetHashCode`, `==`, `!=` (60 kg equals 60,0 kg, same hash). No `record`.
- [x] Hand-written `IComparable<Weight>`; `<`, `>`, `<=`, `>=` use it.
- [x] Operators `+`, `-` (Weight and Weight) and `* decimal`; no `decimal * Weight`.
- [x] `IFormattable`, case-insensitive: `"G"`/null/empty → `62,5 kg` (lt-LT), `62.5 kg` (en-US), trailing zeros trimmed (`60 kg`); `"N"` → number only; `"LB"` → `137,8 lb` for 62,5 kg (1 lb = 0.45359237 kg, 1 decimal, away from zero); unknown format throws `FormatException`; null provider uses the current culture.
- [x] `TryParse(string?, IFormatProvider?, out Weight)` strips an optional `kg` suffix (any case) with an explicitly typed `Range` variable; accepts `62,5 kg`, `62,5kg`, `62,5` (lt-LT) and `62.5 kg` (en-US); rejects null, empty, negative, `lb` and garbage. Call sites use `out var`.
- [x] Tests cover every bullet above.
- [x] Homework rows 2, 3, 4, 6, 12, 14 (`is` in `Equals`) and the `Weight.TryParse` part of 17 filled in, each with its test.

## Deviations

- `TryParse` uses `NumberStyles.AllowDecimalPoint` instead of the spec's `NumberStyles.Number`. With `Number`, an en-US provider accepted `62,5` as 625 kg and `4,5` as 45 kg. Thousands separators are now rejected (test `WeightParsingTests.RejectsThousandsSeparator`); nothing legitimate is lost under the 500 kg limit. The spec line was updated to match.
