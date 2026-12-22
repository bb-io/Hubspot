using System.Reflection;
using Apps.Hubspot.Api;
using Apps.Hubspot.Constants;
using Apps.Hubspot.Models.Dtos.Pages;
using Apps.Hubspot.Models.Requests;
using Apps.Hubspot.Webhooks;
using Apps.Hubspot.Webhooks.Models;
using Blackbird.Applications.SDK.Blueprints;
using Blackbird.Applications.SDK.Blueprints.Interfaces.CMS;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Authentication;
using Blackbird.Applications.Sdk.Common.Invocation;
using Blackbird.Applications.Sdk.Common.Polling;
using Tests.Hubspot.Base;

namespace Tests.Hubspot.Polling;

[TestClass]
public class MultiflightEventsTests
{
    private static readonly InvocationContext OfflineContext = new()
    {
        AuthenticationCredentialsProviders = [new AuthenticationCredentialsProvider(CredsNames.AccessToken, "token")]
    };

    private static IEnumerable<object[]> PollingEventMethods => typeof(PollingList).Assembly.GetTypes()
        .SelectMany(type => type.GetMethods())
        .Where(method => method.GetCustomAttribute<PollingEventAttribute>() is not null)
        .Select(method => new object[] { method.DeclaringType!, method.Name });

    [TestMethod]
    [DynamicData(nameof(PollingEventMethods))]
    public void PollingEvent_StartsOneFlightPerItem(Type eventList, string methodName)
    {
        var method = eventList.GetMethod(methodName)!;
        var outputType = GetOutputType(method);

        Assert.IsNotNull(method.GetCustomAttribute<MultipleEventsAttribute>());
        Assert.IsTrue(outputType.IsGenericType && outputType.GetGenericTypeDefinition() == typeof(List<>), $"Output is {outputType.Name}");
    }

    [TestMethod]
    [DynamicData(nameof(PollingEventMethods))]
    public async Task PollingEvent_FirstPoll_OnlyStoresBaseline(Type eventList, string methodName)
    {
        var method = eventList.GetMethod(methodName)!;
        var arguments = method.GetParameters().Select(p => Activator.CreateInstance(p.ParameterType)).ToArray();

        dynamic poll = method.Invoke(Activator.CreateInstance(eventList, OfflineContext), arguments)!;
        var response = await poll;

        Assert.IsFalse((bool)response.FlyBird);
        Assert.IsNotNull((object?)response.Memory);
    }

    [TestMethod]
    public void BlueprintEvent_ReturnsSingleContentItems()
    {
        var method = typeof(PollingList).GetMethod(nameof(PollingList.OnContentCreatedOrUpdated))!;
        var blueprint = method.GetCustomAttributesData().Single(x => x.AttributeType == typeof(BlueprintEventDefinitionAttribute));

        Assert.AreEqual(BlueprintEvent.ContentCreatedOrUpdated, (BlueprintEvent)blueprint.ConstructorArguments.Single().Value!);
        Assert.IsTrue(typeof(IDownloadContentInput).IsAssignableFrom(GetOutputType(method).GetGenericArguments().Single()));
    }

    [TestMethod]
    public async Task OnBlogPostsCreatedOrUpdated_CreatedPostThatWasAlsoUpdated_StartsOneFlight()
    {
        using var server = new FakeApiServer(url => url.Contains("createdAt__gt")
            ? """{"total":1,"results":[{"id":"new","translatedFromId":"source"}]}"""
            : """{"total":2,"results":[{"id":"new"},{"id":"old"}]}""");
        var request = new PollingEventRequest<PageMemory> { Memory = new PageMemory { LastPollingTime = DateTime.UtcNow.AddHours(-1) } };

        var response = await new FakeApiPollingList(OfflineContext, server.Url).OnBlogPostsCreatedOrUpdated(request, new LanguageRequest());

        Assert.IsTrue(response.FlyBird);
        CollectionAssert.AreEqual(
            new[] { ("new", "created"), ("old", "updated") },
            response.Result!.Select(post => (post.Id, post.EventType)).ToArray());
        Assert.AreEqual("source", response.Result![0].TranslatedFromId);
    }

    [TestMethod]
    public void PagePollingDto_CopiesEveryPageProperty()
    {
        var page = new PageDto();
        var properties = typeof(PageDto).GetProperties();
        foreach (var property in properties)
            property.SetValue(page, property.PropertyType == typeof(string) ? property.Name : property.PropertyType == typeof(bool) ? true : 7);

        var item = new PagePollingDto(page, "created");

        foreach (var property in properties)
            Assert.AreEqual(property.GetValue(page), property.GetValue(item), property.Name);
        Assert.AreEqual("created", item.EventType);
    }

    private static Type GetOutputType(MethodInfo method) =>
        method.ReturnType.GetGenericArguments().Single().GetGenericArguments().Last();

    private class FakeApiPollingList(InvocationContext invocationContext, string url) : PollingList(invocationContext)
    {
        protected override HubspotClient Client { get; } = new(url);
    }
}
