#define NOMINMAX
#include <windows.h>
#include <iostream>
#include <stdexcept>
#include <string>
#include <winrt/Windows.Foundation.Collections.h>
#include "runner/general_settings_snapshot.h"
#include "runner/settings_open_request.h"

void Require(bool value, const char* message)
{
    if (!value) throw std::runtime_error(message);
}

int main()
{
    using namespace winrt::Windows::Data::Json;
    winrt::init_apartment(winrt::apartment_type::multi_threaded);
    try
    {
        const auto current = JsonObject::Parse(LR"({"startup":false,"enabled":{"AIHub":true,"NetMap":false},"ui_font_size":14})");
        auto durable = JsonObject::Parse(LR"({"extra":{"preserve":true},"ui_font_size":14.0,"enabled":{"NetMap":false,"AIHub":true},"startup":false})");
        Require(!general_settings_snapshot::needs_save(durable, current), "Object order/formatting/unknown fields must not trigger a write.");
        Require(general_settings_snapshot::needs_save(JsonObject{}, current), "A missing settings file must be initialized.");
        durable.SetNamedValue(L"ui_font_size", JsonValue::CreateNumberValue(16));
        Require(general_settings_snapshot::needs_save(durable, current), "Changed owned fields must be persisted.");
        const auto merged = general_settings_snapshot::merge(durable, current);
        Require(merged.GetNamedObject(L"extra").GetNamedBoolean(L"preserve") && merged.GetNamedNumber(L"ui_font_size") == 14,
                "A required write preserves fields outside Runner ownership.");
        Require(durable.GetNamedNumber(L"ui_font_size") == 16, "Preparing a write must not mutate the read snapshot.");
        durable = JsonObject::Parse(LR"({"startup":false,"enabled":{"AIHub":false,"NetMap":false},"ui_font_size":14})");
        Require(general_settings_snapshot::needs_save(durable, current), "Nested module state changes must be detected.");
        durable = JsonObject::Parse(LR"({"startup":"false","enabled":{"AIHub":true,"NetMap":false},"ui_font_size":14})");
        Require(general_settings_snapshot::needs_save(durable, current), "Value types are significant.");

        auto request = JsonObject::Parse(LR"({"page":"Dashboard","request_id":"0123456789abcdef0123456789abcdef"})");
        for (const auto page : { L"Dashboard", L"Overview", L"Awake", L"LightSwitch", L"Localserver", L"UDPtest", L"NetMap", L"AIHub", L"Winget" })
        {
            request.SetNamedValue(L"page", JsonValue::CreateStringValue(page));
            Require(settings_open_request::valid(request), "A supported Settings page was rejected.");
        }
        for (const auto page : { L"", L"General", L"..\\Kit.exe", L"Dashboard --exit", L"Unknown" })
        {
            request.SetNamedValue(L"page", JsonValue::CreateStringValue(page));
            Require(!settings_open_request::valid(request), "Unrecognized/arbitrary page data was accepted.");
        }
        request.SetNamedValue(L"page", JsonValue::CreateStringValue(L"Dashboard"));
        request.SetNamedValue(L"request_id", JsonValue::CreateStringValue(L"bad"));
        Require(!settings_open_request::valid(request), "An invalid correlation id was accepted.");
        request.SetNamedValue(L"request_id", JsonValue::CreateStringValue(L"0123456789abcdef0123456789abcdef"));
        request.SetNamedValue(L"extra", JsonValue::CreateBooleanValue(true));
        Require(!settings_open_request::valid(request), "Unexpected request fields were accepted.");
        std::cout << "PASS Settings entry policies: no-op snapshot, initialization, changed state, preserved fields, page/id whitelist." << std::endl;
        return 0;
    }
    catch (const std::exception& error)
    {
        std::cerr << error.what() << std::endl;
        return 1;
    }
    catch (const winrt::hresult_error& error)
    {
        std::wcerr << error.message().c_str() << std::endl;
        return 2;
    }
}
