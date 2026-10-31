using GVX.Engine.Scene;

namespace GVX.Tests.Engine.Scene;

public class OrbitCameraInputTests
{
    [Fact]
    public void WithoutPressing_TheCameraDoesNotMove()
    {
        var input = new OrbitCameraInput();

        Assert.Equal(CameraDragMode.None, input.GetMode(isShiftDown: false));
        Assert.Equal(CameraDragMode.None, input.GetMode(isShiftDown: true));
    }

    [Fact]
    public void RightButtonOverTheScene_Orbits()
    {
        var input = new OrbitCameraInput();

        input.ButtonPressed(CameraButton.Right, isOverScene: true);

        Assert.Equal(CameraDragMode.Orbit, input.GetMode(isShiftDown: false));
    }

    [Fact]
    public void ShiftAndRightButtonOverTheScene_Pans()
    {
        var input = new OrbitCameraInput();

        input.ButtonPressed(CameraButton.Right, isOverScene: true);

        Assert.Equal(CameraDragMode.Pan, input.GetMode(isShiftDown: true));
    }

    [Fact]
    public void MiddleButtonOverTheScene_Pans()
    {
        var input = new OrbitCameraInput();

        input.ButtonPressed(CameraButton.Middle, isOverScene: true);

        Assert.Equal(CameraDragMode.Pan, input.GetMode(isShiftDown: false));
    }

    [Theory]
    [InlineData(CameraButton.Right)]
    [InlineData(CameraButton.Middle)]
    public void APressOutsideTheScene_NeverMovesTheCamera(CameraButton button)
    {
        var input = new OrbitCameraInput();

        input.ButtonPressed(button, isOverScene: false);

        Assert.Equal(CameraDragMode.None, input.GetMode(isShiftDown: false));
        Assert.Equal(CameraDragMode.None, input.GetMode(isShiftDown: true));
    }

    [Theory]
    [InlineData(CameraButton.Right)]
    [InlineData(CameraButton.Middle)]
    public void ReleasingTheButton_StopsTheCamera(CameraButton button)
    {
        var input = new OrbitCameraInput();
        input.ButtonPressed(button, isOverScene: true);

        input.ButtonReleased(button);

        Assert.Equal(CameraDragMode.None, input.GetMode(isShiftDown: false));
    }

    [Fact]
    public void ReleasingOneButton_KeepsTheOther()
    {
        var input = new OrbitCameraInput();
        input.ButtonPressed(CameraButton.Right, isOverScene: true);
        input.ButtonPressed(CameraButton.Middle, isOverScene: true);

        input.ButtonReleased(CameraButton.Middle);

        Assert.Equal(CameraDragMode.Orbit, input.GetMode(isShiftDown: false));
    }

    [Fact]
    public void ANewPress_ForgetsWhereThePreviousOneStarted()
    {
        var input = new OrbitCameraInput();
        input.ButtonPressed(CameraButton.Right, isOverScene: true);
        input.ButtonReleased(CameraButton.Right);

        input.ButtonPressed(CameraButton.Right, isOverScene: false);

        Assert.Equal(CameraDragMode.None, input.GetMode(isShiftDown: false));
    }
}
