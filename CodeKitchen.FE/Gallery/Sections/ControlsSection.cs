namespace CodeKitchen.FE.Gallery.Sections;

[QuickMarkup("""
    double GalleryNumber = 3;
    string GalleryText = "Gallery sample text";
    bool GalleryChecked = true;
    string? GallerySelection = "main";
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <PageHeading Title="Native controls"
                         Description="Native controls the app uses, each in its product configuration." />
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Button and SplitButton" />
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`>
                    <Button Content="Gallery button" AutomationProperties.AutomationId="GalleryButton"
                            @Click+=`LogButtonAsync()` />
                    <Button Content="Gallery disabled button" AutomationProperties.AutomationId="GalleryButtonDisabled"
                            IsEnabled=false />
                    <SplitButton AutomationProperties.Name="Gallery split button"
                                 AutomationProperties.AutomationId="GallerySplitButton"
                                 Flyout=galleryMenu=<MenuFlyout Placement=BottomEdgeAlignedRight>
                        <MenuFlyoutItem Text="Gallery menu item"
                                        AutomationProperties.AutomationId="GallerySplitMenuItem"
                                        @Click+=`LogSplitItemAsync()` />
                    </MenuFlyout>>
                        <TextBlock Text="Gallery split" VerticalAlignment=Center />
                    </SplitButton>
                </StackPanel>
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Text and number input" />
                <TextBox Header="Gallery text" PlaceholderText="Type a gallery sample"
                         AutomationProperties.AutomationId="GalleryTextBox"
                         Text<=>`GalleryText` />
                <NumberBox Header="Gallery number" Minimum=1 Width=`KitchenMetrics.FormFieldWidth`
                           AutomationProperties.AutomationId="GalleryNumberBox"
                           Value<=>`GalleryNumber` />
                <CheckBox Content="Gallery check box" AutomationProperties.AutomationId="GalleryCheckBox"
                          IsChecked=`GalleryChecked`
                          IsChecked+=>`isChecked => GalleryChecked = isChecked == true` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ComboBox with typed item template" />
                <ComboBox Header="Gallery base branch" Width=`KitchenMetrics.FormFieldWidth`
                          AutomationProperties.AutomationId="GalleryComboBox"
                          ItemsSource=`ComboItems` SelectedItem=`GallerySelection`
                          SelectedItem+=>`selected => GallerySelection = selected as string`
                          ItemTemplate=template (string? item) {
                              <TextBlock Text=`item ?? ""` />
                          } />
                <Button Content="Log control values" AutomationProperties.AutomationId="GalleryControlsLog"
                        HorizontalAlignment=Left @Click+=`LogValuesAsync()` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Progress indicators" />
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap` VerticalAlignment=Center>
                    <ProgressRing IsActive=true Width=`KitchenMetrics.ProgressIndicatorSize` Height=`KitchenMetrics.ProgressIndicatorSize`
                                  AutomationProperties.Name="Gallery progress active" />
                    <ProgressRing IsActive=false Width=`KitchenMetrics.ProgressIndicatorSize` Height=`KitchenMetrics.ProgressIndicatorSize`
                                  AutomationProperties.Name="Gallery progress inactive" />
                    <ProgressBar Value=50 Minimum=0 Maximum=100 Width=180
                                 AutomationProperties.Name="Gallery progress bar" />
                </StackPanel>
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Expander" />
                <Expander Header="Gallery expander" AutomationProperties.AutomationId="GalleryExpander"
                          HorizontalAlignment=Stretch HorizontalContentAlignment=Stretch>
                    <TextBlock Text="Gallery expander content expands locally and persists nothing." TextWrapping=Wrap />
                </Expander>
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="NavigationViewItem states" />
                <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                    <NavigationViewItem Content="Gallery navigation item — selected" IsSelected=true
                                        AutomationProperties.AutomationId="GalleryNavItemSelected" />
                    <NavigationViewItem Content="Gallery navigation item" IsSelected=false
                                        AutomationProperties.AutomationId="GalleryNavItem" />
                </StackPanel>
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class ControlsSection : IQuickMarkupComponent<UIElement>
{
    private GalleryEventLog log = null!;

    private static readonly IReadOnlyList<string> ComboItems = ["main", "develop", "gallery/base-ref"];

    [QuickMarkupConstructor]
    private void Ctor(GalleryEventLog galleryLog)
    {
        log = galleryLog;
        Init(galleryLog);
    }

    private Task LogButtonAsync()
    {
        log.Add("Controls.Button.Clicked");
        return Task.CompletedTask;
    }

    private Task LogSplitItemAsync()
    {
        log.Add("Controls.SplitButton.MenuItemClicked");
        return Task.CompletedTask;
    }

    private Task LogValuesAsync()
    {
        log.Add($"Controls.Values text='{GalleryText}' number={GalleryNumber} checked={GalleryChecked} selection='{GallerySelection ?? ""}'");
        return Task.CompletedTask;
    }
}
