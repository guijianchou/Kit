// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;

using Kit.GPOWrapper;
using Kit.Settings.UI.Controls;
using Kit.Settings.UI.Helpers;
using Kit.Settings.UI.Library;
using Kit.Settings.UI.Library.Helpers;
using Kit.Settings.UI.Library.Interfaces;
using Kit.Settings.UI.Library.Utilities;
using Kit.Settings.UI.Services;
using Kit.Settings.UI.Views;
using ManagedCommon;
using Microsoft.UI.Dispatching;

namespace Kit.Settings.UI.ViewModels
{
    public partial class DashboardViewModel : PageViewModelBase, ILiveLocalizable
    {
        private readonly object _sortLock = new object();

        protected override string ModuleName => "Dashboard";

        private readonly DispatcherQueue dispatcher;
        private readonly ISettingsRepository<GeneralSettings> settingsRepository;
        private readonly QuickAccessViewModel quickAccessViewModel;
        private readonly List<DashboardListItem> moduleItems = new List<DashboardListItem>();
        private readonly Dictionary<ModuleType, (bool TargetState, long Timestamp)> _pendingTransitions = new();
        private static readonly long TransitionLockTicks = System.Diagnostics.Stopwatch.Frequency * 2; // 2.0s cold-start grace window

        private GeneralSettings generalSettingsConfig;
        private DashboardSortOrder dashboardSortOrder;
        private bool isUpdatingFromUI;
        private bool isSorting;
        private bool isDisposed;

        private Microsoft.Windows.ApplicationModel.Resources.ResourceLoader ResourceLoader => ResourceLoaderInstance.ResourceLoader;

        public Func<string, int> SendConfigMSG { get; }

        public ObservableCollection<DashboardListItem> AllModules { get; } = new ObservableCollection<DashboardListItem>();

        public ObservableCollection<QuickAccessItem> QuickAccessItems => quickAccessViewModel.Items;

        public int VisibleQuickAccessItemsCount => quickAccessViewModel.VisibleItemCount;

        public string PowerToysVersion => Helper.GetProductVersion();

        public DashboardSortOrder DashboardSortOrder
        {
            get => generalSettingsConfig.DashboardSortOrder;
            set
            {
                if (dashboardSortOrder != value)
                {
                    dashboardSortOrder = value;
                    generalSettingsConfig.DashboardSortOrder = value;
                    SendConfigMSG(new OutGoingGeneralSettings(generalSettingsConfig).ToString());
                    OnPropertyChanged(nameof(DashboardSortOrder));
                    SortModuleList();
                }
            }
        }

        public DashboardViewModel(ISettingsRepository<GeneralSettings> settingsRepository, Func<string, int> ipcMSGCallBackFunc)
        {
            dispatcher = DispatcherQueue.GetForCurrentThread();
            this.settingsRepository = settingsRepository;
            generalSettingsConfig = settingsRepository.SettingsConfig;
            dashboardSortOrder = generalSettingsConfig.DashboardSortOrder;

            this.settingsRepository.SettingsChanged += OnSettingsChanged;
            SendConfigMSG = ipcMSGCallBackFunc;

            quickAccessViewModel = new QuickAccessViewModel(
                this.settingsRepository,
                new QuickAccessLauncher(),
                moduleType => ModuleGpoHelper.GetModuleGpoConfiguration(moduleType) == GpoRuleConfigured.Disabled,
                moduleType => ModuleGpoHelper.GetModuleGpoConfiguration(moduleType) == GpoRuleConfigured.Enabled,
                ResourceLoader,
                moduleTypes: KitModuleCatalog.DashboardModules,
                fallbackLauncher: OpenModuleSettingsFromQuickAccess);
            quickAccessViewModel.PropertyChanged += OnQuickAccessPropertyChanged;

            BuildModuleList();
            SortModuleList();
        }

        private void OnQuickAccessPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(QuickAccessViewModel.VisibleItemCount))
            {
                OnPropertyChanged(nameof(VisibleQuickAccessItemsCount));
            }
        }

        private bool OpenModuleSettingsFromQuickAccess(ModuleType moduleType)
        {
            NavigationService.Navigate(ModuleGpoHelper.GetModulePageType(moduleType));
            return true;
        }

        public void RefreshLocalization()
        {
            if (isDisposed)
            {
                return;
            }

            foreach (var item in moduleItems)
            {
                item.Label = ResourceLoader.GetString(ModuleHelper.GetModuleLabelResourceName(item.Tag));
            }

            quickAccessViewModel.RefreshLocalization(ResourceLoader);
            RefreshOverviewLocalization();
            RefreshUpdateLocalization();
            SortModuleList();
        }

        private void OnSettingsChanged(GeneralSettings newSettings)
        {
            if (isDisposed)
            {
                return;
            }

            RunOnUiThread(() =>
            {
                if (isDisposed)
                {
                    return;
                }

                generalSettingsConfig = newSettings;

                // Clear transition lock early if incoming settings have caught up
                lock (_pendingTransitions)
                {
                    if (_pendingTransitions.Count > 0)
                    {
                        var resolved = new List<ModuleType>();
                        foreach (var (mod, (target, _)) in _pendingTransitions)
                        {
                            if (ModuleHelper.GetIsModuleEnabled(newSettings, mod) == target)
                            {
                                resolved.Add(mod);
                            }
                        }

                        foreach (var mod in resolved)
                        {
                            _pendingTransitions.Remove(mod);
                        }
                    }
                }

                if (dashboardSortOrder != generalSettingsConfig.DashboardSortOrder)
                {
                    dashboardSortOrder = generalSettingsConfig.DashboardSortOrder;
                    OnPropertyChanged(nameof(DashboardSortOrder));
                }

                ModuleEnabledChangedOnSettingsPage();
            });
        }

        private void BuildModuleList()
        {
            moduleItems.Clear();

            foreach (ModuleType moduleType in KitModuleCatalog.DashboardModules)
            {
                GpoRuleConfigured gpo = ModuleGpoHelper.GetModuleGpoConfiguration(moduleType);
                var newItem = new DashboardListItem()
                {
                    Tag = moduleType,
                    Label = ResourceLoader.GetString(ModuleHelper.GetModuleLabelResourceName(moduleType)),
                    IsEnabled = gpo == GpoRuleConfigured.Enabled || (gpo != GpoRuleConfigured.Disabled && ModuleHelper.GetIsModuleEnabled(generalSettingsConfig, moduleType)),
                    IsLocked = gpo == GpoRuleConfigured.Enabled || gpo == GpoRuleConfigured.Disabled,
                    Icon = ModuleHelper.GetModuleTypeFluentIconName(moduleType),
                    IsNew = false,
                    ClickCommand = new RelayCommand<object>(DashboardListItemClick),
                };
                newItem.EnabledChangedCallback = EnabledChangedOnUI;
                moduleItems.Add(newItem);
            }
        }

        private void SortModuleList()
        {
            if (isSorting)
            {
                return;
            }

            lock (_sortLock)
            {
                isSorting = true;
                try
                {
                    var sortedItems = (DashboardSortOrder switch
                    {
                        DashboardSortOrder.ByStatus => moduleItems.OrderByDescending(x => x.IsEnabled).ThenBy(x => x.Label),
                        _ => moduleItems.OrderBy(x => x.Label),
                    }).ToList();

                    if (AllModules.Count == 0)
                    {
                        foreach (var item in sortedItems)
                        {
                            AllModules.Add(item);
                        }

                        return;
                    }

                    for (int i = 0; i < sortedItems.Count; i++)
                    {
                        var currentItem = sortedItems[i];
                        var currentIndex = AllModules.IndexOf(currentItem);

                        if (currentIndex != -1 && currentIndex != i)
                        {
                            AllModules.Move(currentIndex, i);
                        }
                    }
                }
                finally
                {
                    RunOnUiThread(() => isSorting = false);
                }
            }
        }

        private void RefreshModuleList()
        {
            foreach (var item in moduleItems)
            {
                GpoRuleConfigured gpo = ModuleGpoHelper.GetModuleGpoConfiguration(item.Tag);
                bool isPending = false;
                bool pendingTargetState = false;
                lock (_pendingTransitions)
                {
                    if (_pendingTransitions.TryGetValue(item.Tag, out var transition))
                    {
                        long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - transition.Timestamp;
                        if (elapsed < TransitionLockTicks)
                        {
                            isPending = true;
                            pendingTargetState = transition.TargetState;
                        }
                        else
                        {
                            _pendingTransitions.Remove(item.Tag);
                        }
                    }
                }

                bool newEnabledState = isPending
                    ? pendingTargetState
                    : (gpo == GpoRuleConfigured.Enabled || (gpo != GpoRuleConfigured.Disabled && ModuleHelper.GetIsModuleEnabled(generalSettingsConfig, item.Tag)));
                bool newLockedState = gpo == GpoRuleConfigured.Enabled || gpo == GpoRuleConfigured.Disabled;

                if (item.IsEnabled != newEnabledState)
                {
                    item.UpdateStatus(newEnabledState);
                }

                if (item.IsLocked != newLockedState)
                {
                    item.IsLocked = newLockedState;
                }
            }

            SortModuleList();
        }

        private void EnabledChangedOnUI(ModuleListItem item)
        {
            var dashboardListItem = (DashboardListItem)item;
            var isEnabled = dashboardListItem.IsEnabled;

            if (isSorting)
            {
                dashboardListItem.UpdateStatus(!isEnabled);
                return;
            }

            isUpdatingFromUI = true;
            try
            {
                lock (_pendingTransitions)
                {
                    _pendingTransitions[dashboardListItem.Tag] = (isEnabled, System.Diagnostics.Stopwatch.GetTimestamp());
                }

                string moduleKey = ModuleHelper.GetModuleKey(dashboardListItem.Tag);
                string moduleStatusJson = $"{{\"module_status\": {{\"{moduleKey}\": {isEnabled.ToString().ToLowerInvariant()}}}}}";
                SendConfigMSG(moduleStatusJson);

                ModuleHelper.SetIsModuleEnabled(generalSettingsConfig, dashboardListItem.Tag, isEnabled);

                if (DashboardSortOrder == DashboardSortOrder.ByStatus)
                {
                    SortModuleList();
                }
            }
            finally
            {
                isUpdatingFromUI = false;
            }
        }

        public void ModuleEnabledChangedOnSettingsPage()
        {
            if (isDisposed || isUpdatingFromUI)
            {
                return;
            }

            try
            {
                RefreshModuleList();
            }
            catch (Exception ex)
            {
                Logger.LogError($"Updating active/disabled modules list failed: {ex.Message}");
            }
        }

        internal void DashboardListItemClick(object sender)
        {
            if (sender is ModuleType moduleType)
            {
                NavigationService.Navigate(ModuleGpoHelper.GetModulePageType(moduleType));
            }
        }

        private void RunOnUiThread(Action action)
        {
            if (dispatcher != null && !dispatcher.HasThreadAccess)
            {
                dispatcher.TryEnqueue(() => action());
                return;
            }

            action();
        }

        public override void Dispose()
        {
            if (isDisposed)
            {
                return;
            }

            isDisposed = true;
            SetOverviewActive(false);
            networkObservations.Dispose();
            SetUpdateStatusActive(false);
            base.Dispose();
            quickAccessViewModel.PropertyChanged -= OnQuickAccessPropertyChanged;
            quickAccessViewModel.Dispose();
            settingsRepository.SettingsChanged -= OnSettingsChanged;
            GC.SuppressFinalize(this);
        }
    }
}
