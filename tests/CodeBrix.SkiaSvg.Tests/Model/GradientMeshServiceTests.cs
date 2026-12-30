using CodeBrix.SkiaSvg.Model;
using CodeBrix.SkiaSvg.Model.Services;
using CodeBrix.SkiaSvg.ShimSkiaSharp;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests.Model;

public class GradientMeshServiceTests
{
    [Fact]
    public void ToShader_is_a_linear_gradient_from_the_first_point_to_the_last()
    {
        //Arrange
        var mesh = new GradientMesh();
        mesh.Points.Add(new GradientMeshPoint(new SKPoint(1, 2), new SKColor(255, 0, 0, 255)));
        mesh.Points.Add(new GradientMeshPoint(new SKPoint(50, 60), new SKColor(0, 255, 0, 255)));
        mesh.Points.Add(new GradientMeshPoint(new SKPoint(3, 4), new SKColor(0, 0, 255, 255)));

        //Act
        var shader = GradientMeshService.ToShader(mesh);

        //Assert
        var gradient = Assert.IsType<LinearGradientShader>(shader);
        Assert.Equal(new SKPoint(1, 2), gradient.Start);
        Assert.Equal(new SKPoint(3, 4), gradient.End);
        Assert.Equal(2, gradient.Colors.Length);
    }

    [Fact]
    public void ToShader_is_null_for_less_than_two_points()
    {
        //Arrange
        var mesh = new GradientMesh();
        mesh.Points.Add(new GradientMeshPoint(new SKPoint(1, 2), new SKColor(255, 0, 0, 255)));

        //Act and assert
        Assert.Null(GradientMeshService.ToShader(mesh));
    }
}
