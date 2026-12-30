using System.Buffers;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.TestFunctions.BBoB;

public static partial class BBoBSuite
{
    public static string GetInstancesByYear(int year) => year switch
    {
        >= 2023 => "1-5,101-110",
        >= 2021 => "1-5,91-100",
        >= 2018 => "1-5,71-80",
        2017 => "1-5,61-70",
        2016 or 0 => "1-5,51-60",
        2015 => "1-5,41-50",
        >= 2013 => "1-5,31-40",
        2012 => "1-5,21-30",
        >= 2010 => "1-15",
        2009 => "1-5,1-5,1-5",
        _ => throw new ArgumentOutOfRangeException(nameof(year), $"Year {year} not defined for BBoB suite.")
    };

    /// <summary>
    ///   Returns function f1 to f24 of the noiseless BBOB suite for (function, dimension, instance), with the same
    ///   values as COCO's.
    /// </summary>
    /// <remarks>
    ///   The functions follow coco_get_bbob_problem of the COCO platform of Hansen, Auger, Ros, Mersmann, Tušar and
    ///   Brockhoff (2021), COCO: A Platform for Comparing Continuous Optimizers in a Black-Box Setting, Optimization
    ///   Methods and Software 36(1). As in COCO, the functions with a rotation support at most 44 dimensions. These are
    ///   all except f1 to f5, f8 and f20.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    ///   <paramref name="function"/> is not between 1 and 24, or <paramref name="dimension"/> is less than 2.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///   <paramref name="dimension"/> is greater than 44 for a function with a rotation.
    /// </exception>
    public static BBoBFunction GetProblem(int function, int dimension, int instance)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dimension, 2);

        return new BBoBInstanceFunction(function, instance, CreateEvaluation(function, dimension, instance))
        {
            Dimension = dimension
        };
    }

    // Each evaluation applies the transformations in the order of COCO's f_*_bbob_problem_allocate, outermost first.
    // Rotated functions reject dimension > 44 in CreateRotationMatrix, so two stackalloc double[dimension] buffers
    // use at most 704 bytes (within the 1024-byte StackAllocation budget).
    private static Func<RealVector, double> CreateEvaluation(int function, int dimension, int instance)
    {
        // f4 and f18 share the seeds of f3 and f17.
        var seed = function switch { 4 => 3, 18 => 17, _ => function } + (10000L * instance);
        var fOpt = Bbob2009ComputeFOpt(function, instance);

        switch (function)
        {
            case 1:
                {
                    var xOpt = CreateXOptArray(dimension, seed);

                    return x =>
                    {
                        var sum = 0.0;
                        for (var i = 0; i < dimension; i++)
                        {
                            var d = x[i] - xOpt[i];
                            sum += d * d;
                        }

                        return sum + fOpt;
                    };
                }
            case 2:
                {
                    var xOpt = CreateXOptArray(dimension, seed);

                    return x =>
                    {
                        var rented = dimension <= 128 ? null : ArrayPool<double>.Shared.Rent(dimension);
                        try
                        {
                            Span<double> z = rented is not null ? rented.AsSpan(0, dimension) : stackalloc double[dimension];
                            Subtract(x, xOpt, z);
                            OscillateInPlace(z);
                            return Functions.FEllipsoidRaw(z) + fOpt;
                        }
                        finally
                        {
                            if (rented is not null)
                                ArrayPool<double>.Shared.Return(rented);
                        }
                    };
                }
            case 3:
                {
                    var xOpt = CreateXOptArray(dimension, seed);
                    var conditioning = CreateConditioningArray(dimension, 10.0);

                    return x =>
                    {
                        var rented = dimension <= 128 ? null : ArrayPool<double>.Shared.Rent(dimension);
                        try
                        {
                            Span<double> z = rented is not null ? rented.AsSpan(0, dimension) : stackalloc double[dimension];
                            Subtract(x, xOpt, z);
                            OscillateInPlace(z);
                            AsymmetrizeInPlace(z, 0.2);
                            MultiplyInPlace(z, conditioning);
                            return Functions.FRastriginRaw(z) + fOpt;
                        }
                        finally
                        {
                            if (rented is not null)
                                ArrayPool<double>.Shared.Return(rented);
                        }
                    };
                }
            case 4:
                {
                    var xOpt = CreateXOptArray(dimension, seed);
                    for (var i = 0; i < dimension; i += 2)
                        xOpt[i] = Math.Abs(xOpt[i]);
                    var conditioning = CreateConditioningArray(dimension, 10.0);

                    return x =>
                    {
                        var rented = dimension <= 128 ? null : ArrayPool<double>.Shared.Rent(dimension);
                        try
                        {
                            Span<double> z = rented is not null ? rented.AsSpan(0, dimension) : stackalloc double[dimension];
                            Subtract(x, xOpt, z);
                            OscillateInPlace(z);
                            SteepenPositiveEvenCoordinatesInPlace(z);
                            MultiplyInPlace(z, conditioning);
                            return Functions.FBuecheRastriginRaw(z) + fOpt + (100.0 * BoundaryPenalty(x));
                        }
                        finally
                        {
                            if (rented is not null)
                                ArrayPool<double>.Shared.Return(rented);
                        }
                    };
                }
            case 5:
                {
                    // The optimum is the corner of the domain in the orthant of the drawn point.
                    var xOpt = CreateXOptArray(dimension, seed);
                    var corner = new double[dimension];
                    for (var i = 0; i < dimension; i++)
                        corner[i] = xOpt[i] < 0.0 ? -5.0 : 5.0;

                    return x => Functions.FLinearSlopeRaw(x, corner) + fOpt;
                }
            case 6:
                {
                    var xOpt = CreateXOptArray(dimension, seed);
                    var data = new FAttractiveSectorData(xOpt);
                    var rotation1 = CreateRotationMatrix(dimension, seed + 1000000);
                    var rotation2 = CreateRotationMatrix(dimension, seed);
                    var conditioning = CreateConditioningArray(dimension, 10.0);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        Subtract(x, xOpt, a);
                        Rotate(a, rotation2, b);
                        MultiplyInPlace(b, conditioning);
                        Rotate(b, rotation1, a);

                        return Math.Pow(OscillateValue(Functions.FAttractiveSectorRaw(a, data)), 0.9) + fOpt;
                    };
                }
            case 7:
                {
                    // The raw function already applies the transformations, the penalty and fopt.
                    var data = new FStepEllipsoidData(
                        CreateXOptArray(dimension, seed),
                        fOpt,
                        CreateRotationMatrix(dimension, seed + 1000000),
                        CreateRotationMatrix(dimension, seed));

                    return x => Functions.FStepEllipsoidRaw(x, data);
                }
            case 8:
                {
                    var xOpt = CreateXOptArray(dimension, seed);
                    for (var i = 0; i < dimension; i++)
                        xOpt[i] *= 0.75;
                    var factor = Math.Max(1.0, Math.Sqrt(dimension) / 8.0);

                    return x =>
                    {
                        var rented = dimension <= 128 ? null : ArrayPool<double>.Shared.Rent(dimension);
                        try
                        {
                            Span<double> z = rented is not null ? rented.AsSpan(0, dimension) : stackalloc double[dimension];
                            for (var i = 0; i < dimension; i++)
                                z[i] = (factor * (x[i] - xOpt[i])) + 1.0;

                            return Functions.FRosenbrockRaw(z) + fOpt;
                        }
                        finally
                        {
                            if (rented is not null)
                                ArrayPool<double>.Shared.Return(rented);
                        }
                    };
                }
            case 9:
                {
                    var rotation = CreateRotationMatrix(dimension, seed);
                    var factor = Math.Max(1.0, Math.Sqrt(dimension) / 8.0);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        CopyToSpan(x, a);
                        Rotate(a, rotation, b);
                        ScaleAndAddInPlace(b, factor, 0.5);

                        return Functions.FRosenbrockRaw(b) + fOpt;
                    };
                }
            case 10:
                {
                    var xOpt = CreateXOptArray(dimension, seed);
                    var rotation = CreateRotationMatrix(dimension, seed + 1000000);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        Subtract(x, xOpt, a);
                        Rotate(a, rotation, b);
                        OscillateInPlace(b);

                        return Functions.FEllipsoidRaw(b) + fOpt;
                    };
                }
            case 11:
                {
                    var xOpt = CreateXOptArray(dimension, seed);
                    var rotation = CreateRotationMatrix(dimension, seed + 1000000);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        Subtract(x, xOpt, a);
                        Rotate(a, rotation, b);
                        OscillateInPlace(b);

                        return Functions.FDiscusRaw(b) + fOpt;
                    };
                }
            case 12:
                {
                    // Unlike the other functions, f12 draws its optimum with the seed of the rotation.
                    var xOpt = CreateXOptArray(dimension, seed + 1000000);
                    var rotation = CreateRotationMatrix(dimension, seed + 1000000);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        Subtract(x, xOpt, a);
                        Rotate(a, rotation, b);
                        AsymmetrizeInPlace(b, 0.5);
                        Rotate(b, rotation, a);

                        return Functions.FBentCigarRaw(a) + fOpt;
                    };
                }
            case 13:
                {
                    var xOpt = CreateXOptArray(dimension, seed);
                    var rotation1 = CreateRotationMatrix(dimension, seed + 1000000);
                    var rotation2 = CreateRotationMatrix(dimension, seed);
                    var conditioning = CreateConditioningArray(dimension, 10.0);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        Subtract(x, xOpt, a);
                        Rotate(a, rotation2, b);
                        MultiplyInPlace(b, conditioning);
                        Rotate(b, rotation1, a);

                        return Functions.FSharpRidgeRaw(a) + fOpt;
                    };
                }
            case 14:
                {
                    var xOpt = CreateXOptArray(dimension, seed);
                    var rotation = CreateRotationMatrix(dimension, seed + 1000000);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        Subtract(x, xOpt, a);
                        Rotate(a, rotation, b);

                        return Functions.FDifferentPowersRaw(b) + fOpt;
                    };
                }
            case 15:
                {
                    var xOpt = CreateXOptArray(dimension, seed);
                    var rotation1 = CreateRotationMatrix(dimension, seed + 1000000);
                    var rotation2 = CreateRotationMatrix(dimension, seed);
                    var conditioning = CreateConditioningArray(dimension, 10.0);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        Subtract(x, xOpt, a);
                        Rotate(a, rotation1, b);
                        OscillateInPlace(b);
                        AsymmetrizeInPlace(b, 0.2);
                        Rotate(b, rotation2, a);
                        MultiplyInPlace(a, conditioning);
                        Rotate(a, rotation1, b);

                        return Functions.FRastriginRaw(b) + fOpt;
                    };
                }
            case 16:
                {
                    var data = CreateWeierstrassData();
                    var xOpt = CreateXOptArray(dimension, seed);
                    var rotation1 = CreateRotationMatrix(dimension, seed + 1000000);
                    var rotation2 = CreateRotationMatrix(dimension, seed);
                    var conditioning = CreateConditioningArray(dimension, 0.01);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        Subtract(x, xOpt, a);
                        Rotate(a, rotation1, b);
                        OscillateInPlace(b);
                        Rotate(b, rotation2, a);
                        MultiplyInPlace(a, conditioning);
                        Rotate(a, rotation1, b);

                        return Functions.FWeierstrassRaw(b, data) + fOpt + (10.0 / dimension * BoundaryPenalty(x));
                    };
                }
            case 17 or 18:
                {
                    var xOpt = CreateXOptArray(dimension, seed);
                    var rotation1 = CreateRotationMatrix(dimension, seed + 1000000);
                    var rotation2 = CreateRotationMatrix(dimension, seed);
                    var conditioning = CreateConditioningArray(dimension, function == 17 ? 10.0 : 1000.0);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        Subtract(x, xOpt, a);
                        Rotate(a, rotation1, b);
                        AsymmetrizeInPlace(b, 0.5);
                        Rotate(b, rotation2, a);
                        MultiplyInPlace(a, conditioning);

                        return Functions.FSchaffersRaw(a) + fOpt + (10.0 * BoundaryPenalty(x));
                    };
                }
            case 19:
                {
                    var rotation = CreateRotationMatrix(dimension, seed);
                    var factor = Math.Max(1.0, Math.Sqrt(dimension) / 8.0);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        CopyToSpan(x, a);
                        Rotate(a, rotation, b);
                        ScaleAndAddInPlace(b, factor, 0.5);

                        return Functions.FGriewankRosenbrockRaw(b) + fOpt;
                    };
                }
            case 20:
                {
                    // Twice the absolute value of each coordinate of the optimum.
                    const double center = 4.2096874637;

                    var draws = new double[dimension];
                    Bbob2009Unif(draws, dimension, seed);
                    var signs = new double[dimension];
                    for (var i = 0; i < dimension; i++)
                        signs[i] = draws[i] < 0.5 ? -2.0 : 2.0;
                    var conditioning = CreateConditioningArray(dimension, 10.0);

                    return x =>
                    {
                        var rentedA = dimension <= 64 ? null : ArrayPool<double>.Shared.Rent(dimension);
                        var rentedB = dimension <= 64 ? null : ArrayPool<double>.Shared.Rent(dimension);
                        try
                        {
                            Span<double> a = rentedA is not null ? rentedA.AsSpan(0, dimension) : stackalloc double[dimension];
                            Span<double> b = rentedB is not null ? rentedB.AsSpan(0, dimension) : stackalloc double[dimension];
                            for (var i = 0; i < dimension; i++)
                                a[i] = signs[i] * x[i];
                            CoupleWithPredecessor(a, center, b);
                            for (var i = 0; i < dimension; i++)
                                b[i] = 100.0 * (((b[i] - center) * conditioning[i]) + center);

                            return Functions.FSchwefelRaw(b) + fOpt;
                        }
                        finally
                        {
                            if (rentedA is not null)
                                ArrayPool<double>.Shared.Return(rentedA);
                            if (rentedB is not null)
                                ArrayPool<double>.Shared.Return(rentedB);
                        }
                    };
                }
            case 21 or 22:
                {
                    // The raw function already applies the rotation and the penalty.
                    var data = CreateGallagherData(dimension, seed, function == 21 ? 101 : 21);

                    return x => Functions.FGallagherRaw(x, data) + fOpt;
                }
            case 23:
                {
                    var xOpt = CreateXOptArray(dimension, seed);
                    var rotation1 = CreateRotationMatrix(dimension, seed + 1000000);
                    var rotation2 = CreateRotationMatrix(dimension, seed);
                    var conditioning = CreateConditioningArray(dimension, 100.0);

                    return x =>
                    {
                        Span<double> a = stackalloc double[dimension];
                        Span<double> b = stackalloc double[dimension];
                        Subtract(x, xOpt, a);
                        Rotate(a, rotation2, b);
                        MultiplyInPlace(b, conditioning);
                        Rotate(b, rotation1, a);

                        return Functions.FKatsuuraRaw(a) + fOpt + BoundaryPenalty(x);
                    };
                }
            case 24:
                {
                    // The raw function already applies the transformations and the penalty.
                    var data = CreateLunacekBiRastriginData(dimension, seed);

                    return x => Functions.FLunacekBiRastriginRaw(x, data) + fOpt;
                }
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(function),
                    $"Cannot retrieve BBoB problem f{function} i{instance} d{dimension}.");
        }
    }

    // The diagonal of Λ^α: α^(i / (2 (n - 1))) for coordinate i.
    private static double[] CreateConditioningArray(int dimension, double alpha)
    {
        var factors = new double[dimension];
        for (var i = 0; i < dimension; i++)
        {
            factors[i] = Math.Pow(alpha, 0.5 * i / (dimension - 1.0));
        }

        return factors;
    }

    private static FWeierstrassData CreateWeierstrassData()
    {
        var data = new FWeierstrassData();
        const int fWeierstrassSummands = 12;
        for (var i = 0; i < fWeierstrassSummands; ++i)
        {
            data.Ak[i] = Math.Pow(0.5, i);
            data.Bk[i] = Math.Pow(3.0, i);
            data.F0 += data.Ak[i] * Math.Cos(2 * Math.PI * data.Bk[i] * 0.5);
        }

        return data;
    }

    private static FGallagherData CreateGallagherData(int dimension, long randomSeed, int numberOfPeaks)
    {
        const double maxCondition = 1000.0;
        var maxCondition1 = 1000.0;
        double[] fitvalues = [1.1, 9.1];
        double b, c;

        switch (numberOfPeaks)
        {
            // Choose b, c and maxCondition1 depending on numberOfPeaks (21 or 101)
            case 101:
                maxCondition1 = Math.Sqrt(maxCondition1);
                b = 10.0;
                c = 5.0;

                break;
            case 21:
                b = 9.8;
                c = 4.9;

                break;
            default:
                throw new ArgumentException(
                  $"Unsupported number of Gallagher peaks: {numberOfPeaks}",
                  nameof(numberOfPeaks));
        }

        var data = new FGallagherData(randomSeed,
          NumberOfPeaks: numberOfPeaks,
          XOpt: new double[dimension],
          Rotation: AllocateMatrix(dimension, dimension),
          XLocal: AllocateMatrix(dimension, numberOfPeaks),
          ArrScales: AllocateMatrix(numberOfPeaks, dimension),
          PeakValues: new double[numberOfPeaks]);

        // 1) Random rotation
        ComputeRotation(data.Rotation, randomSeed, dimension);

        // 2) Build arrCondition and peak_values using a permutation of peaks-1
        var randomNumbers = new double[numberOfPeaks * dimension]; // large enough buffer
        Bbob2009Unif(randomNumbers, numberOfPeaks - 1, data.RandomSeed);

        var rpermPeaks = new FGallagherPermutation[numberOfPeaks - 1];
        for (var i = 0; i < numberOfPeaks - 1; i++)
        {
            rpermPeaks[i] = new FGallagherPermutation(randomNumbers[i], i);
        }

        Array.Sort(rpermPeaks, comparison: (a, b2) => a.Value.CompareTo(b2.Value));

        var arrCondition = new double[numberOfPeaks];
        arrCondition[0] = maxCondition1;
        data.PeakValues[0] = 10.0;

        for (var i = 1; i < numberOfPeaks; i++)
        {
            arrCondition[i] = Math.Pow(
              maxCondition,
              (double)rpermPeaks[i - 1].Index / (numberOfPeaks - 2));

            data.PeakValues[i] =
              (double)(i - 1) / (numberOfPeaks - 2) * (fitvalues[1] - fitvalues[0])
                + fitvalues[0];
        }

        // 3) For each peak, generate a permutation over dimensions and compute arr_scales
        var rpermDims = new FGallagherPermutation[dimension];

        for (var i = 0; i < numberOfPeaks; i++)
        {
            // fresh uniform numbers for this peak
            Bbob2009Unif(randomNumbers, dimension, data.RandomSeed + 1000L * i);

            for (var j = 0; j < dimension; j++)
            {
                rpermDims[j] = new FGallagherPermutation(randomNumbers[j], j);
            }

            Array.Sort(rpermDims, comparison: (a, b2) => a.Value.CompareTo(b2.Value));

            for (var j = 0; j < dimension; j++)
            {
                data.ArrScales[i][j] =
                  Math.Pow(
                    arrCondition[i],
                    (double)rpermDims[j].Index / (dimension - 1) - 0.5);
            }
        }

        // 4) Generate xopt and local optima x_local
        Bbob2009Unif(randomNumbers, dimension * numberOfPeaks, data.RandomSeed);

        for (var i = 0; i < dimension; i++)
        {
            // Global optimum location (also used as problem->best_parameter in COCO)
            var xi = 0.8 * (b * randomNumbers[i] - c);
            data.XOpt[i] = xi;

            // Local peaks
            for (var j = 0; j < numberOfPeaks; j++)
            {
                var sum = 0.0;
                var baseIndex = j * dimension;

                for (var k = 0; k < dimension; k++)
                {
                    var val = b * randomNumbers[baseIndex + k] - c;
                    sum += data.Rotation[i][k] * val;
                }

                if (j == 0)
                {
                    // First peak is treated specially (scaled by 0.8)
                    sum *= 0.8;
                }

                data.XLocal[i][j] = sum;
            }
        }

        return data;
    }

    private static FLunacekBiRastriginData CreateLunacekBiRastriginData(int dimension, long rseed)
    {
        const double mu0 = 2.5;

        // Allocate and fill data (mirrors f_lunacek_bi_rastrigin_bbob_problem_allocate)
        var data = new FLunacekBiRastriginData(
          new double[dimension],
          AllocateMatrix(dimension, dimension),
          AllocateMatrix(dimension, dimension)
        );

        // These two lines are in the original C code.
        // Note: xopt is later overwritten with ±0.5 * mu0 based on a Gaussian sign.
        ComputeXOpt(data.XOpt, rseed);
        ComputeRotation(data.Rot1, rseed + 1000000L, dimension);
        ComputeRotation(data.Rot2, rseed, dimension);

        // Compute best solution and final xopt: +/- 0.5 * mu0 depending on Gaussian sign
        var tmpvect = new double[dimension];
        Bbob2009Gauss(tmpvect, dimension, rseed);

        for (var i = 0; i < dimension; i++)
        {
            var xi = 0.5 * mu0;
            if (tmpvect[i] < 0.0)
            {
                xi *= -1.0;
            }
            data.XOpt[i] = xi;
        }

        return data;
    }

    public readonly record struct FGallagherPermutation(double Value, int Index);

    #region Helpers to mimic BBoB creation

    private static void ComputeXOpt(double[] xopt, long seed)
    {
        var dim = xopt.Length;

        // Generate uniform values in [0,1) — you must implement this to match COCO
        Bbob2009Unif(xopt, dim, seed);

        for (var i = 0; i < dim; i++)
        {
            // xopt[i] = 8 * floor(1e4 * xopt[i]) / 1e4 - 4;
            var v = xopt[i];
            var bucket = (long)Math.Floor(1e4 * v);
            xopt[i] = 8.0 * (bucket / 1e4) - 4.0;

            // If exactly 0.0 → set to -1e−5
            if (bucket == 5000)
            {
                xopt[i] = -1e-5;
            }
        }
    }

    private static double Bbob2009ComputeFOpt(int function, int instance)
    {
        long randomSeed = function switch
        {
            // Special seeds for certain functions (copied exactly from COCO)
            4 => 3,
            18 => 17,
            101 or 102 or 103 or 107 or 108 or 109 => 1,
            104 or 105 or 106 or 110 or 111 or 112 => 8,
            113 or 114 or 115 => 7,
            116 or 117 or 118 => 10,
            119 or 120 or 121 => 14,
            122 or 123 or 124 => 17,
            125 or 126 or 127 => 19,
            128 or 129 or 130 => 21,
            _ => function
        };

        var rrseed = randomSeed + 10000L * instance;

        var gval = Bbob2009GaussSingle(rrseed);
        var gval2 = Bbob2009GaussSingle(rrseed + 1);

        // bbob2009_round(100. * 100. * gval / gval2) / 100.
        var ratio = 100.0 * 100.0 * gval / gval2;
        var rounded = Bbob2009Round(ratio) / 100.0;

        // clamp to [-1000, 1000]
        var clamped = Math.Max(-1000.0, Math.Min(1000.0, rounded));

        return clamped;
    }

    private static void Bbob2009Unif(double[] r, int N, long inseed)
    {
        var aktseed = inseed;

        if (aktseed < 0)
        {
            aktseed = -aktseed;
        }
        if (aktseed < 1)
        {
            aktseed = 1;
        }

        var rgrand = new long[32];
        long tmp;

        // Seed warm-up loop
        for (var i = 39; i >= 0; i--)
        {
            tmp = (long)Math.Floor(aktseed / 127773.0);

            aktseed = 16807 * (aktseed - tmp * 127773) - 2836 * tmp;

            if (aktseed < 0)
            {
                aktseed += 2147483647;
            }

            if (i < 32)
            {
                rgrand[i] = aktseed;
            }
        }

        var aktrand = rgrand[0];

        // Generate N uniform values
        for (var i = 0; i < N; i++)
        {
            tmp = (long)Math.Floor(aktseed / 127773.0);

            aktseed = 16807 * (aktseed - tmp * 127773) - 2836 * tmp;

            if (aktseed < 0)
            {
                aktseed += 2147483647;
            }

            tmp = (long)Math.Floor(aktrand / 67108865.0);
            aktrand = rgrand[tmp];
            rgrand[tmp] = aktseed;

            r[i] = aktrand == 0
                ? 1e-99
                : aktrand / 2.147483647e9; // exactly the same divisor as COCO
        }
    }

    private static void Bbob2009Gauss(double[] g, int n, long seed)
    {
        if (n < 0 || n > g.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        if (2 * n >= 6000)
        {
            throw new ArgumentException("2 * N must be < 6000, as in original COCO code.", nameof(n));
        }

        // Generate 2N uniforms using the COCO RNG we translated earlier
        var uniftmp = new double[2 * n];
        Bbob2009Unif(uniftmp, 2 * n, seed);

        for (var i = 0; i < n; i++)
        {
            var u1 = uniftmp[i];
            var u2 = uniftmp[n + i];

            // Box-Muller transform
            var val = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);

#pragma warning disable S1244
            if (val == 0.0)
#pragma warning restore S1244
            {
                val = 1e-99;
            }

            g[i] = val;
        }
    }

    private static double Bbob2009GaussSingle(long seed)
    {
        var g = new double[1];
        Bbob2009Gauss(g, 1, seed);

        return g[0];
    }

    private static double Bbob2009Round(double x) => Math.Floor(x + 0.5);

    private static double[][] AllocateMatrix(int rows, int cols)
    {
        var m = new double[rows][];
        for (var r = 0; r < rows; r++)
        {
            m[r] = new double[cols];
        }

        return m;
    }

    private static void Reshape(double[][] B, double[] vector, int rows, int cols)
    {
        for (var col = 0; col < cols; col++)
        {
            for (var row = 0; row < rows; row++)
            {
                B[row][col] = vector[col * rows + row];
            }
        }
    }

    private static void ComputeRotation(double[][] b, long seed, int dim)
    {
        if (dim * dim >= 2000)
        {
            throw new ArgumentException("DIM * DIM must be < 2000 per COCO constraint.");
        }

        var gVector = new double[dim * dim];

        // Fill with Gaussians using the COCO RNG
        Bbob2009Gauss(gVector, dim * dim, seed);

        // Reshape gvect → matrix B
        Reshape(b, gVector, dim, dim);

        // Gram-Schmidt orthonormalization of columns
        for (var i = 0; i < dim; i++)
        {
            // Subtract projections onto previous columns
            for (var j = 0; j < i; j++)
            {
                var dot = 0.0;

                for (var k = 0; k < dim; k++)
                {
                    dot += b[k][i] * b[k][j];
                }

                for (var k = 0; k < dim; k++)
                {
                    b[k][i] -= dot * b[k][j];
                }
            }

            // Normalize column i
            var norm = 0.0;
            for (var k = 0; k < dim; k++)
            {
                norm += b[k][i] * b[k][i];
            }

            norm = Math.Sqrt(norm);

            for (var k = 0; k < dim; k++)
            {
                b[k][i] /= norm;
            }
        }
    }

    private static double[][] CreateRotationMatrix(int dim, long seed)
    {
        var B = AllocateMatrix(dim, dim);
        ComputeRotation(B, seed, dim);

        return B;
    }

    private static double[] CreateXOptArray(int dimension, long randomSeed)
    {
        var bestParameter = new double[dimension]; // placeholder
        ComputeXOpt(bestParameter, randomSeed);

        return bestParameter;
    }

    #endregion
}
