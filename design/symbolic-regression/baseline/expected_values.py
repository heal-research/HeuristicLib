"""Derives the literals of SymbolicRegressionReferenceTests without HeuristicLib.

Standard library only. Rational cases stay exact until they are printed. Run it from any directory:

    python expected_values.py
"""

from decimal import Decimal, getcontext
from fractions import Fraction as F

getcontext().prec = 50

# The first four rows train the calibration. The last two are held out.
TRAINING_ROWS = 4
X0 = [1, 2, 3, 4, 5, 6]
X1 = [2, 1, 4, 3, 2, 4]
TARGET = [3, 1, 4, 8]


def dec(value):
    value = F(value)
    return Decimal(value.numerator) / Decimal(value.denominator)


# name: (formula over x0, x1 and the adjustable values, original values, replacement values)
CASES = {
    "adjustable slope and offset": (lambda x, z, a, b: a * x + b, [2, -1], [-1, F(1, 2)]),
    "fixed values only": (lambda x, z: 2 * x + 1, [], []),
    "equal fixed and adjustable values": (lambda x, z, a: 2 * x + a * z, [2], [-1]),
    "one draft used twice": (lambda x, z, a, b: a * x + b * z, [F(1, 2), F(1, 2)], [1, -1]),
    "nested quotient": (lambda x, z, a: F(x - a) / (z + 1), [3], [1]),
    "exponential and logarithm": (
        lambda x, z, a, b: dec(a) * (dec(b) * x).exp() + Decimal(z).ln(),
        [F(1, 2), F(-1, 4)],
        [2, F(1, 2)],
    ),
    "constant on the training rows": (lambda x, z, a: dec((x - z) ** 2 + a).sqrt(), [3], [8]),
    "adjustable constant": (lambda x, z, a: a, [5], [-2]),
}


def mean(values):
    return sum(values) / len(values)


def calibrate(raw, target):
    """Ordinary least squares of target on raw. A constant raw prediction maps to the mean target."""
    raw_mean, target_mean = mean(raw), mean(target)
    variance = sum((z - raw_mean) ** 2 for z in raw)
    if variance == 0:
        return 0 * raw_mean, target_mean
    slope = sum((z - raw_mean) * (y - target_mean) for z, y in zip(raw, target)) / variance
    return slope, target_mean - slope * raw_mean


def mean_squared_error(predicted, target):
    return mean([(p - y) ** 2 for p, y in zip(predicted, target)])


def show(value):
    return repr(float(value))


def show_all(values):
    return "[" + ", ".join(show(value) for value in values) + "]"


def report(name, raw, target):
    convert = Decimal if isinstance(raw[0], Decimal) else F
    raw = [convert(z) for z in raw]
    target = [convert(y) for y in target]
    training = raw[: len(target)]
    slope, intercept = calibrate(training, target)
    calibrated = [intercept + slope * z for z in raw]
    print(name)
    print("  raw             ", show_all(raw))
    print("  raw MSE         ", show(mean_squared_error(training, target)))
    print("  slope, intercept", show(slope), show(intercept))
    print("  calibrated      ", show_all(calibrated))
    print("  calibrated MSE  ", show(mean_squared_error(calibrated[: len(target)], target)))


for name, (formula, original, replacement) in CASES.items():
    report(name, [formula(x, z, *original) for x, z in zip(X0, X1)], TARGET)
    print("  replaced raw    ", show_all([formula(x, z, *replacement) for x, z in zip(X0, X1)]))

report("S1", [2 * x for x in (0, 1, 2, 3)], [1 - 6 * x for x in (0, 1, 2)])
