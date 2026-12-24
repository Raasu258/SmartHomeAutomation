using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

internal static class StepperMotor
{
    private const double StepsPerTurn = 200;   // übliche Bauart, 1,8° pro Schritt

    // So viele Impulse pro Sekunde braucht der Motor für ein Tempo (m/s) an der Rolle.
    public static double StepsPerSecond(double speed) => speed / (2 * Math.PI * MotorDrive.RollerRadius) * StepsPerTurn;
}
