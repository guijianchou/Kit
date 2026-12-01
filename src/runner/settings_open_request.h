#pragma once

#include <string_view>
#include <winrt/Windows.Data.Json.h>

namespace settings_open_request
{
    inline bool allowed_page(std::wstring_view page)
    {
        return page == L"Dashboard" || page == L"Overview" || page == L"Awake" ||
               page == L"LightSwitch" || page == L"Localserver" || page == L"UDPtest" ||
               page == L"NetMap" || page == L"AIHub" || page == L"Winget";
    }

    inline bool valid(const winrt::Windows::Data::Json::JsonObject& request)
    {
        using namespace winrt::Windows::Data::Json;
        if (request.Size() != 2 || !request.HasKey(L"page") || !request.HasKey(L"request_id") ||
            request.GetNamedValue(L"page").ValueType() != JsonValueType::String ||
            request.GetNamedValue(L"request_id").ValueType() != JsonValueType::String)
        {
            return false;
        }

        const auto id = request.GetNamedString(L"request_id");
        if (id.size() != 32 || !allowed_page(request.GetNamedString(L"page"))) return false;
        for (const auto character : id)
        {
            if (!((character >= L'0' && character <= L'9') || (character >= L'a' && character <= L'f'))) return false;
        }

        return true;
    }
}
