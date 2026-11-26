using GarageLogiq.Domain.Abstractions;
using Shouldly;
using Xunit;

namespace GarageLogiq.UnitTests.Domain;

public sealed class ResultTests
{
    [Fact]
    public void Success_ShouldCreateSuccessfulResultWithNoError()
    {
        Result result = Result.Success();

        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        result.Error.ShouldBe(Error.None);
    }

    [Fact]
    public void Failure_WithNonEmptyError_ShouldCreateFailedResult()
    {
        Error error = Error.NotFound("Vehicle.NotFound", "Vehicle was not found.");

        Result<Guid> result = Result.Failure<Guid>(error);

        result.IsFailure.ShouldBeTrue();
        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldBe(error);
        Should.Throw<InvalidOperationException>(() => _ = result.Value);
    }

    [Fact]
    public void Failure_WithErrorNone_ShouldThrowArgumentException()
    {
        Should.Throw<ArgumentException>(() => Result.Failure(Error.None));
    }

    [Fact]
    public void Match_OnGenericResult_ShouldInvokeMatchingBranch()
    {
        Result<int> success = Result.Success(42);
        Result<int> failure = Result.Failure<int>(Error.Conflict("Vehicle.DuplicateVin", "Duplicate VIN."));

        string successOutput = success.Match(
            onSuccess: value => $"OK:{value}",
            onFailure: err => $"ERR:{err.Code}");

        string failureOutput = failure.Match(
            onSuccess: value => $"OK:{value}",
            onFailure: err => $"ERR:{err.Code}");

        successOutput.ShouldBe("OK:42");
        failureOutput.ShouldBe("ERR:Vehicle.DuplicateVin");
    }

    [Fact]
    public void ValidationError_FromResults_ShouldCollectOnlyFailedErrors()
    {
        Error err1 = Error.Validation("Vin.InvalidLength", "VIN must be 17 characters.");
        Error err2 = Error.Validation("Odometer.Negative", "Odometer cannot be negative.");

        Result[] results =
        [
            Result.Failure(err1),
            Result.Success(),
            Result.Failure(err2)
        ];

        ValidationError validationError = ValidationError.FromResults(results);

        validationError.Type.ShouldBe(ErrorType.Validation);
        validationError.Errors.ShouldBe([err1, err2]);
    }
}
