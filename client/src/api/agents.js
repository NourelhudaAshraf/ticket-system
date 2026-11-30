import client from './client.js'

// Agents with their category: [{ id, name, categoryId, categoryName, isDefaultAgent }]. With
// categoryId, only that category's agents. Agents and admins only.
export const listAgents = (categoryId) =>
  client.get('/agents', { params: { categoryId } }).then((r) => r.data)
