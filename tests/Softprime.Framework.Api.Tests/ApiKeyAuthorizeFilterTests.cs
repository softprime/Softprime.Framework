using System;
using System.Collections.Generic;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Primitives;
using Xunit;

namespace Softprime.Framework.Api.Tests
{
    public class ApiKeyAuthorizeFilterTests
    {
        [Theory]
        [InlineData("X-Test-Key", "fixture-key")]
        [InlineData("x-test-key", "fixture-key")]
        public void OnActionExecuting_MatchingKey_LeavesTheActionEligible(string header, string value)
        {
            var filter = new ApiKeyAuthorizeFilter("X-Test-Key", "fixture-key");
            var context = CreateContext();
            context.HttpContext.Request.Headers[header] = value;

            filter.OnActionExecuting(context);

            context.Result.Should().BeNull();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("wrong-key")]
        [InlineData("FIXTURE-KEY")]
        public void OnActionExecuting_MissingOrDifferentKey_SetsForbiddenResult(string value)
        {
            var filter = new ApiKeyAuthorizeFilter("X-Test-Key", "fixture-key");
            var context = CreateContext();
            if (value != null)
                context.HttpContext.Request.Headers["X-Test-Key"] = value;

            filter.OnActionExecuting(context);

            context.Result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(403);
        }

        [Fact]
        public void OnActionExecuting_KeyInQueryOrUnconfiguredHeader_DoesNotAuthorize()
        {
            var filter = new ApiKeyAuthorizeFilter("X-Test-Key", "fixture-key");
            var context = CreateContext();
            context.HttpContext.Request.QueryString = new QueryString("?X-Test-Key=fixture-key");
            context.HttpContext.Request.Headers["ApiKey"] = "fixture-key";

            filter.OnActionExecuting(context);

            context.Result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(403);
        }

        [Fact]
        public void OnActionExecuting_ValidKey_PreservesResultSetByAnotherFilter()
        {
            var filter = new ApiKeyAuthorizeFilter("X-Test-Key", "fixture-key");
            var context = CreateContext();
            context.HttpContext.Request.Headers["X-Test-Key"] = "fixture-key";
            var existing = new StatusCodeResult(409);
            context.Result = existing;

            filter.OnActionExecuting(context);

            context.Result.Should().BeSameAs(existing);
        }

        [Fact]
        public void OnActionExecuting_DuplicateValues_SetsForbiddenResult()
        {
            var filter = new ApiKeyAuthorizeFilter("X-Test-Key", "fixture-key");
            var context = CreateContext();
            context.HttpContext.Request.Headers["X-Test-Key"] = new StringValues(new[] { "fixture-key", "fixture-key" });

            filter.OnActionExecuting(context);

            context.Result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(403);
        }

        [Theory]
        [InlineData("fixture")]
        [InlineData("fixture-key-extra")]
        [InlineData("fixture-key ")]
        [InlineData(" fixture-key")]
        public void OnActionExecuting_DifferentLengthKey_SetsForbiddenResult(string value)
        {
            var filter = new ApiKeyAuthorizeFilter("X-Test-Key", "fixture-key");
            var context = CreateContext();
            context.HttpContext.Request.Headers["X-Test-Key"] = value;

            filter.OnActionExecuting(context);

            context.Result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(403);
        }

        [Fact]
        public void OnActionExecuting_NullHeaderValueEntry_SetsForbiddenResult()
        {
            var filter = new ApiKeyAuthorizeFilter("X-Test-Key", "fixture-key");
            var context = CreateContext();
            context.HttpContext.Request.Headers["X-Test-Key"] = new StringValues(new string[] { null });

            filter.OnActionExecuting(context);

            context.Result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(403);
        }

        [Fact]
        public void OnActionExecuting_Utf8Key_AuthorizesOnlyExactMatch()
        {
            const string utf8Key = "chave-ação-segura-01";
            var filter = new ApiKeyAuthorizeFilter("X-Test-Key", utf8Key);

            var validContext = CreateContext();
            validContext.HttpContext.Request.Headers["X-Test-Key"] = utf8Key;
            filter.OnActionExecuting(validContext);
            validContext.Result.Should().BeNull();

            var invalidContext = CreateContext();
            invalidContext.HttpContext.Request.Headers["X-Test-Key"] = "chave-acao-segura-01";
            filter.OnActionExecuting(invalidContext);
            invalidContext.Result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(403);
        }

        [Fact]
        public void OnActionExecuting_EmptyConfiguredKey_RejectsMissingHeaderAndAuthorizesEmptyHeader()
        {
            var filter = new ApiKeyAuthorizeFilter("X-Test-Key", string.Empty);

            var missingContext = CreateContext();
            filter.OnActionExecuting(missingContext);
            missingContext.Result.Should().BeOfType<StatusCodeResult>().Which.StatusCode.Should().Be(403);

            var emptyContext = CreateContext();
            emptyContext.HttpContext.Request.Headers["X-Test-Key"] = string.Empty;
            filter.OnActionExecuting(emptyContext);
            emptyContext.Result.Should().BeNull();
        }

        [Theory]
        [InlineData(null, "fixture-key")]
        [InlineData("X-Test-Key", null)]
        public void Constructor_NullArguments_ThrowsArgumentNullException(string nameApiKey, string apiKey)
        {
            Action act = () => _ = new ApiKeyAuthorizeFilter(nameApiKey, apiKey);

            act.Should().Throw<ArgumentNullException>();
        }

        private static ActionExecutingContext CreateContext()
        {
            var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
            return new ActionExecutingContext(
                actionContext, new List<IFilterMetadata>(), new Dictionary<string, object>(), new object());
        }
    }
}
