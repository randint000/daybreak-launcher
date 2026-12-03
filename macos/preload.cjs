const { contextBridge, ipcRenderer } = require("electron");

contextBridge.exposeInMainWorld("daybreak", {
  entries: () => ipcRenderer.invoke("daybreak:entries"),
  play: id => ipcRenderer.invoke("daybreak:play", id),
  add: () => ipcRenderer.invoke("daybreak:add"),
  remove: id => ipcRenderer.invoke("daybreak:remove", id),
  calculator: () => ipcRenderer.invoke("daybreak:calculator")
});
