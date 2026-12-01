#pragma once

#include <winrt/Windows.Data.Json.h>

namespace general_settings_snapshot
{
    inline bool equivalent(const winrt::Windows::Data::Json::IJsonValue& left,
                           const winrt::Windows::Data::Json::IJsonValue& right)
    {
        using namespace winrt::Windows::Data::Json;
        if (left.ValueType() != right.ValueType()) return false;
        switch (left.ValueType())
        {
        case JsonValueType::Null:
            return true;
        case JsonValueType::Boolean:
            return left.GetBoolean() == right.GetBoolean();
        case JsonValueType::Number:
            return left.GetNumber() == right.GetNumber();
        case JsonValueType::String:
            return left.GetString() == right.GetString();
        case JsonValueType::Array:
        {
            const auto a = left.GetArray();
            const auto b = right.GetArray();
            if (a.Size() != b.Size()) return false;
            for (uint32_t index = 0; index < a.Size(); ++index)
            {
                if (!equivalent(a.GetAt(index), b.GetAt(index))) return false;
            }
            return true;
        }
        case JsonValueType::Object:
        {
            const auto a = left.GetObjectW();
            const auto b = right.GetObjectW();
            if (a.Size() != b.Size()) return false;
            for (const auto& item : a)
            {
                if (!b.HasKey(item.Key()) || !equivalent(item.Value(), b.GetNamedValue(item.Key()))) return false;
            }
            return true;
        }
        default:
            return false;
        }
    }

    // Compare the fields Runner owns. Extra durable fields belong to other
    // consumers and neither require a write nor get removed by a launch.
    inline bool needs_save(const winrt::Windows::Data::Json::JsonObject& durable,
                           const winrt::Windows::Data::Json::JsonObject& current)
    {
        for (const auto& item : current)
        {
            if (!durable.HasKey(item.Key()) || !equivalent(item.Value(), durable.GetNamedValue(item.Key()))) return true;
        }
        return false;
    }

    inline winrt::Windows::Data::Json::JsonObject merge(const winrt::Windows::Data::Json::JsonObject& durable,
                                                      const winrt::Windows::Data::Json::JsonObject& current)
    {
        auto result = winrt::Windows::Data::Json::JsonObject::Parse(durable.Stringify());
        for (const auto& item : current) result.SetNamedValue(item.Key(), item.Value());
        return result;
    }
}
