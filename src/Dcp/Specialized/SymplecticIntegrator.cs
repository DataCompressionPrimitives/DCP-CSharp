using System;

namespace Dcp.Specialized
{
    /// <summary>Symplectic Euler particle trajectory integrator with energy and momentum diagnostics.</summary>
    public static class SymplecticIntegrator
    {
        /// <summary>Integrates positions and velocities, returning immutable trajectory diagnostics.</summary>
        public static Result Simulate(double[] initialPositions, double[] initialVelocities, int steps, double timeStep, IAcceleration acceleration)
        {
            if (acceleration == null)
            {
                throw new ArgumentNullException(nameof(acceleration));
            }

            return SimulateCore(
                initialPositions,
                initialVelocities,
                steps,
                timeStep,
                delegate (int step, int dimension, double[] positions)
                {
                    return acceleration.Accelerate(step, dimension, positions);
                });
        }

        /// <summary>Integrates positions and velocities using an acceleration function.</summary>
        public static Result Simulate(double[] initialPositions, double[] initialVelocities, int steps, double timeStep, Func<int, int, double[], double> acceleration)
        {
            if (acceleration == null)
            {
                throw new ArgumentNullException(nameof(acceleration));
            }

            return SimulateCore(initialPositions, initialVelocities, steps, timeStep, acceleration);
        }

        private static Result SimulateCore(double[] initialPositions, double[] initialVelocities, int steps, double timeStep, Func<int, int, double[], double> acceleration)
        {
            if (initialPositions == null)
            {
                throw new ArgumentNullException(nameof(initialPositions));
            }

            if (initialVelocities == null)
            {
                throw new ArgumentNullException(nameof(initialVelocities));
            }

            if (initialPositions.Length != initialVelocities.Length)
            {
                throw new ArgumentException("Positions and velocities must have equal lengths.");
            }

            if (steps < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(steps), "Steps must be non-negative: " + steps);
            }

            if (!(timeStep > 0.0) || double.IsNaN(timeStep) || double.IsInfinity(timeStep))
            {
                throw new ArgumentOutOfRangeException(nameof(timeStep), "Time step must be positive and finite.");
            }

            int dimensions = initialPositions.Length;
            double[] positions = new double[dimensions];
            double[] velocities = new double[dimensions];
            for (int index = 0; index < dimensions; index++)
            {
                positions[index] = initialPositions[index];
                velocities[index] = initialVelocities[index];
            }

            double initialEnergy = KineticEnergy(velocities) + PotentialEnergy(positions, acceleration, 0);
            double initialMomentum = Momentum(velocities);
            for (int step = 0; step < steps; step++)
            {
                for (int dimension = 0; dimension < dimensions; dimension++)
                {
                    velocities[dimension] += acceleration(step, dimension, positions) * timeStep;
                }

                for (int dimension = 0; dimension < dimensions; dimension++)
                {
                    positions[dimension] += velocities[dimension] * timeStep;
                }
            }

            double finalEnergy = KineticEnergy(velocities) + PotentialEnergy(positions, acceleration, steps);
            double finalMomentum = Momentum(velocities);
            return new Result(positions, velocities, initialEnergy, finalEnergy, initialMomentum, finalMomentum);
        }

        private static double KineticEnergy(double[] velocities)
        {
            double energy = 0.0;
            for (int index = 0; index < velocities.Length; index++)
            {
                energy += 0.5 * velocities[index] * velocities[index];
            }

            return energy;
        }

        private static double PotentialEnergy(double[] positions, Func<int, int, double[], double> acceleration, int step)
        {
            double energy = 0.0;
            for (int dimension = 0; dimension < positions.Length; dimension++)
            {
                energy += -0.5 * positions[dimension] * acceleration(step, dimension, positions);
            }

            return energy;
        }

        private static double Momentum(double[] velocities)
        {
            double momentum = 0.0;
            for (int index = 0; index < velocities.Length; index++)
            {
                momentum += velocities[index];
            }

            return momentum;
        }

        /// <summary>Position-dependent acceleration provider.</summary>
        public interface IAcceleration
        {
            /// <summary>Returns acceleration for one dimension at a step and position vector.</summary>
            double Accelerate(int step, int dimension, double[] positions);
        }

        /// <summary>Immutable trajectory result.</summary>
        public sealed class Result
        {
            private readonly double[] positionsValue;
            private readonly double[] velocitiesValue;
            private readonly double initialEnergyValue;
            private readonly double finalEnergyValue;
            private readonly double initialMomentumValue;
            private readonly double finalMomentumValue;

            /// <summary>Creates an immutable trajectory result.</summary>
            public Result(
                double[] positions,
                double[] velocities,
                double initialEnergy,
                double finalEnergy,
                double initialMomentum,
                double finalMomentum)
            {
                if (positions == null)
                {
                    throw new ArgumentNullException(nameof(positions));
                }

                if (velocities == null)
                {
                    throw new ArgumentNullException(nameof(velocities));
                }

                positionsValue = Copy(positions);
                velocitiesValue = Copy(velocities);
                initialEnergyValue = initialEnergy;
                finalEnergyValue = finalEnergy;
                initialMomentumValue = initialMomentum;
                finalMomentumValue = finalMomentum;
            }

            /// <summary>Returns a copy of the final positions.</summary>
            public double[] Positions()
            {
                return Copy(positionsValue);
            }

            /// <summary>Returns a copy of the final velocities.</summary>
            public double[] Velocities()
            {
                return Copy(velocitiesValue);
            }

            /// <summary>The initial kinetic plus potential energy.</summary>
            public double InitialEnergy { get { return initialEnergyValue; } }

            /// <summary>The final kinetic plus potential energy.</summary>
            public double FinalEnergy { get { return finalEnergyValue; } }

            /// <summary>The initial momentum.</summary>
            public double InitialMomentum { get { return initialMomentumValue; } }

            /// <summary>The final momentum.</summary>
            public double FinalMomentum { get { return finalMomentumValue; } }

            private static double[] Copy(double[] source)
            {
                double[] copy = new double[source.Length];
                Array.Copy(source, copy, source.Length);
                return copy;
            }
        }
    }
}
