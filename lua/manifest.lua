local manifest = {}

local export_names_key = "get_export_names"

function manifest.register(functions)
    if type(functions) ~= "table" then
        error("manifest.register 需要一个以名称为键、以函数为值的表", 2)
    end

    local exports = {}
    local names = {}

    for name, fn in next, functions do
        if type(name) ~= "string" or not name:match("^[A-Za-z_][A-Za-z0-9_]*$") then
            error("manifest.register 的导出名称必须是 ASCII 标识符", 2)
        end
        if name == export_names_key then
            error("manifest.register 保留了名称 " .. export_names_key, 2)
        end
        if type(fn) ~= "function" then
            error("manifest.register 的导出项 '" .. name .. "' 必须是函数", 2)
        end

        exports[name] = fn
        names[#names + 1] = name
    end

    table.sort(names)
    local names_text = table.concat(names, "\n")
    exports[export_names_key] = function()
        return names_text
    end

    return exports
end

return manifest
