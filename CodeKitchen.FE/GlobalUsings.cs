global using System.Collections.Immutable;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.Logging;
global using QuickMarkup.Infra;
global using QuickMarkup.Infra.Collections;
global using QuickMarkup.SourceGen;
global using QuickMarkup.WinUI;
global using Microsoft.UI.Xaml;
global using Microsoft.UI.Xaml.Automation;
global using Microsoft.UI.Xaml.Controls;
global using Microsoft.UI.Xaml.Input;
global using Microsoft.UI.Xaml.Media;
global using Microsoft.UI.Text;
global using ApplicationExecutionState = Windows.ApplicationModel.Activation.ApplicationExecutionState;
global using Color = Windows.UI.Color;

global using CodeKitchen.Contracts.Api;
global using CodeKitchen.Contracts.Agents;
global using CodeKitchen.Contracts.Benches;
global using CodeKitchen.Contracts.Common;
global using CodeKitchen.Contracts.Events;
global using CodeKitchen.Contracts.Git;
global using CodeKitchen.Contracts.Kitchens;
global using CodeKitchen.Contracts.Operations;
global using CodeKitchen.Contracts.Orders;
global using CodeKitchen.FE.Composition;
global using CodeKitchen.FE.DesignSystem;
global using CodeKitchen.FE.DesignSystem.Components;
global using CodeKitchen.FE.Features.Chat.Components;
global using CodeKitchen.FE.Features.Orders.Components;
global using CodeKitchen.FE.Features.Benches.Components;
global using CodeKitchen.FE.Features.Orders.Forms;
global using CodeKitchen.FE.Features.Benches.Forms;
global using CodeKitchen.FE.Gallery;
global using CodeKitchen.FE.Pages;
global using CodeKitchen.FE.Pages.Shell;
global using CodeKitchen.FE.State;
global using CodeKitchen.Hosting;

[assembly: QuickMarkupNewLifecycle]
[assembly: QuickMarkupFramework(typeof(WinUIFramework))]
